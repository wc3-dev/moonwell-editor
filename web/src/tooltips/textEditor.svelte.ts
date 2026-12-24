import { Editor, Extension, Mark, Node } from "@tiptap/core";
import Document from "@tiptap/extension-document";
import HardBreak from "@tiptap/extension-hard-break";
import Paragraph from "@tiptap/extension-paragraph";
import Text from "@tiptap/extension-text";
import { UndoRedo } from "@tiptap/extensions/undo-redo";
import { Plugin } from "@tiptap/pm/state";
import type { EditorView } from "@tiptap/pm/view";
import type { Chip } from "./chips.ts";
import { colorMark, documentOf, inlineOf, piecesIn, placeholderNode } from "./document.ts";
import { cssColor, lineBreakOf, markupColor, markupOf, piecesOf } from "./markup.ts";
import { askedAfterSlash, inPlace, type Suggestion } from "./suggestions.ts";

type Host = {
  /** Its name for screen readers. */
  label: string;
  /** Whether it is of a single line, as a title is: Enter does nothing in it. */
  oneLine: boolean;
  /** The most characters its markup may have; null for any number. */
  limit: number | null;
  /** The values a `/` lists for what is typed after it. */
  suggest: (asked: string) => Suggestion[];
  /** The user changed the text. */
  changed: (markup: string) => void;
  /** The cursor came into the text. */
  focused: () => void;
};

/** The list a `/` opened: where the `/` and what follows it are in the text, what it lists, and which of it is chosen. */
type List = { from: number; to: number; values: Suggestion[]; chosen: number; place: DOMRect };

const inlineChip =
  "mx-px inline-block cursor-default rounded-ui border border-current/40 bg-white/10 px-1 align-baseline text-[0.85em] leading-tight";

/**
 * One text of a tooltip, edited as it looks (mdlsvensson, 2026-10-27), on TipTap (mdlsvensson, 2026-10-28): its colours, its
 * lines, and its placeholders as chips that say what they stand for. What is copied is the game's markup, and a paste is
 * read as that, so both keep colours and placeholders. Ctrl Z and Ctrl Y undo and redo in the text.
 */
export class TextEditor {
  /** The values listed under a `/`; null when none are. */
  list = $state.raw<List | null>(null);
  readonly #host: Host;
  readonly #lineBreak: string;
  #markup: string;
  #chipOf: (code: string) => Chip;
  #element: HTMLElement | null = null;
  #editor: Editor | null = null;
  /** Whether the cursor has been in the text. Until then a value goes in at the end. */
  #entered = false;
  /** Where a `/` is whose list the user closed; -1 for none. */
  #closed = -1;

  /** @param chipOf What a placeholder says in the text. */
  constructor(host: Host, markup: string, chipOf: (code: string) => Chip) {
    this.#host = host;
    this.#markup = markup;
    this.#chipOf = chipOf;
    this.#lineBreak = lineBreakOf(markup);
  }

  /** Puts the text in an element of the page. */
  readonly attach = (element: HTMLElement): (() => void) => {
    this.#element = element;
    const { label, oneLine } = this.#host;
    const editor = new Editor({
      element,
      extensions: this.#extensions(),
      content: this.#content(),
      editorProps: {
        attributes: {
          class: "min-h-[1.4em] break-words whitespace-pre-wrap outline-none",
          role: "textbox",
          "aria-multiline": String(!oneLine),
          "aria-label": label,
          spellcheck: "false",
        },
        clipboardTextSerializer: (slice) => this.#markupOf(slice.content.toJSON() ?? []),
        handlePaste: (_, event) => {
          // An image, or files, have no text: nothing is pasted, as the browser does it.
          const text = event.clipboardData?.getData("text/plain") ?? "";
          if (text) editor.commands.insertContent(inlineOf(piecesOf(text, oneLine)));
          return true;
        },
      },
      onUpdate: () => {
        this.#markup = this.#markupOf([editor.getJSON()]);
        this.#host.changed(this.#markup);
      },
      onFocus: () => {
        this.#entered = true;
        this.#host.focused();
      },
      onBlur: () => {
        this.list = null;
      },
    });
    this.#editor = editor;
    return () => {
      this.#editor = null;
      editor.destroy();
    };
  };

  /** Shows another text, unless it is the one that is there. */
  show(markup: string): void {
    if (markup === this.#markup) return;
    this.#markup = markup;
    this.#editor?.commands.setContent(this.#content(), { emitUpdate: false });
  }

  /** Has the placeholders say something else, and leaves the cursor and what can be undone alone. */
  describe(chipOf: (code: string) => Chip): void {
    this.#chipOf = chipOf;
    for (const element of this.#element?.querySelectorAll<HTMLElement>("[data-code]") ?? []) {
      const { label, title } = chipOf(element.dataset.code ?? "");
      if (element.textContent !== label) element.textContent = label;
      element.title = title;
    }
  }

  /** Colours what is selected in a `#rrggbb`, or takes its colour away. */
  color(css: string | null): void {
    if (!this.#editor || !this.#entered || this.#editor.state.selection.empty) return;
    const chain = this.#editor.chain().focus();
    if (css) chain.setMark(colorMark, { color: markupColor(css) }).run();
    else chain.unsetMark(colorMark).run();
  }

  /** Puts a placeholder in at the cursor. */
  insert(code: string): void {
    this.#editor
      ?.chain()
      .focus(this.#entered ? null : "end")
      .insertContent({ type: placeholderNode, attrs: { code } })
      .run();
  }

  // The list of a `/`.

  /** Puts a value of the list in, in the place of the `/` and what follows it. */
  pick(at: number): void {
    const { list } = this;
    const value = list?.values[at];
    if (!list || !value) return;
    this.list = null;
    const { from, to } = list;
    const placeholder = { type: placeholderNode, attrs: { code: value.code } };
    this.#editor?.chain().focus().insertContentAt({ from, to }, placeholder).run();
  }

  choose(at: number): void {
    if (this.list) this.list = { ...this.list, chosen: at };
  }

  /** Closes the list. It stays closed for this `/`. */
  readonly closeList = (): void => {
    this.#closed = this.list?.from ?? -1;
    this.list = null;
  };

  #listAt(view: EditorView): void {
    const { selection } = view.state;
    const { $from: at } = selection;
    const before = at.parent.textBetween(0, at.parentOffset, "\n", inPlace);
    const asked = view.hasFocus() && selection.empty ? askedAfterSlash(before) : null;
    if (asked === null) {
      this.list = null;
      this.#closed = -1;
      return;
    }
    const from = selection.from - asked.length - 1;
    const values = from === this.#closed ? [] : this.#host.suggest(asked);
    if (values.length === 0) {
      this.list = null;
      return;
    }
    const { left, top, bottom } = view.coordsAtPos(from);
    const chosen = this.list?.from === from ? Math.min(this.list.chosen, values.length - 1) : 0;
    const place = new DOMRect(left, top, 0, bottom - top);
    this.list = { from, to: selection.from, values, chosen, place };
  }

  #keyInList(event: KeyboardEvent): boolean {
    const { list } = this;
    if (!list || event.isComposing) return false;
    const { length } = list.values;
    switch (event.key) {
      case "ArrowDown":
        this.choose((list.chosen + 1) % length);
        return true;
      case "ArrowUp":
        this.choose((list.chosen + length - 1) % length);
        return true;
      case "Enter":
      case "Tab":
        this.pick(list.chosen);
        return true;
      case "Escape":
        // The dialog under the list stays open.
        event.stopPropagation();
        this.closeList();
        return true;
      default:
        return false;
    }
  }

  // The text.

  #content() {
    return documentOf(piecesOf(this.#markup, this.#host.oneLine));
  }

  #markupOf(nodes: Parameters<typeof piecesIn>[0]): string {
    return markupOf(piecesIn(nodes), this.#lineBreak);
  }

  #extensions() {
    const { oneLine, limit } = this.#host;
    const lengthOf = (document: { toJSON: () => unknown }) =>
      this.#markupOf([document.toJSON() as object]).length;

    const Color = Mark.create({
      name: colorMark,
      addAttributes: () => ({ color: { default: null } }),
      parseHTML: () => [
        { tag: "span[data-color]", getAttrs: ({ dataset }) => ({ color: dataset.color }) },
      ],
      renderHTML: ({ mark }) => {
        const color = String(mark.attrs.color);
        return ["span", { "data-color": color, style: `color: ${cssColor(color)}` }, 0];
      },
    });
    const Placeholder = Node.create({
      name: placeholderNode,
      group: "inline",
      inline: true,
      atom: true,
      addAttributes: () => ({ code: { default: "" } }),
      parseHTML: () => [
        { tag: "span[data-code]", getAttrs: ({ dataset }) => ({ code: dataset.code }) },
      ],
      renderHTML: ({ node }) => {
        const code = String(node.attrs.code);
        const { label, title } = this.#chipOf(code);
        const chip = { "data-code": code, title, class: inlineChip, contenteditable: "false" };
        return ["span", chip, label];
      },
      renderText: ({ node }) => String(node.attrs.code),
    });
    const Lines = Extension.create({
      name: "lines",
      priority: 1000,
      addKeyboardShortcuts() {
        const start = () => oneLine || this.editor.commands.setHardBreak();
        return { Enter: start, "Shift-Enter": start, "Mod-Enter": start };
      },
    });
    // World Editor's box takes no more either (mdlsvensson, 2026-10-29). A text that is too long already can be shortened.
    const Limit = Extension.create({
      name: "limit",
      addProseMirrorPlugins: () => [
        new Plugin({
          filterTransaction: (transaction, { doc }) => {
            if (!limit || !transaction.docChanged) return true;
            const length = lengthOf(transaction.doc);
            return length <= limit || length <= lengthOf(doc);
          },
        }),
      ],
    });
    // It comes before the keys that start a line, so that Enter puts in the value chosen.
    const Slash = Extension.create({
      name: "slash",
      priority: 1100,
      addProseMirrorPlugins: () => [
        new Plugin({
          view: () => ({ update: (view) => this.#listAt(view) }),
          props: { handleKeyDown: (_, event) => this.#keyInList(event) },
        }),
      ],
    });
    const OneParagraph = Document.extend({ content: "paragraph" });
    return [
      OneParagraph,
      Paragraph,
      Text,
      HardBreak,
      UndoRedo,
      Color,
      Placeholder,
      Lines,
      Limit,
      Slash,
    ];
  }
}
