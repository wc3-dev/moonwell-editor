import { type ChainedCommands, Editor } from "@tiptap/core";
import HardBreak from "@tiptap/extension-hard-break";
import Paragraph from "@tiptap/extension-paragraph";
import Text from "@tiptap/extension-text";
import { UndoRedo } from "@tiptap/extensions/undo-redo";
import type { Transaction } from "@tiptap/pm/state";
import type { EditorView } from "@tiptap/pm/view";
import type { Chip } from "./chips.ts";
import { colorMark, documentOf, inlineOf, piecesIn } from "./document.ts";
import { lineBreakOf, markupColor, markupOf, type Piece, piecesOf } from "./markup.ts";
import { askedAfterSlash, inPlace, type Suggestion } from "./suggestions.ts";
import { Color, lineKeys, longest, OneParagraph, placeholder, slashKeys } from "./textParts.ts";

type Host = {
  /** Its name for screen readers. */
  label: string;
  /** Whether it is of a single line, as a title is: Enter does nothing in it. One that has more lines already keeps them. */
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
          if (text) putIn(editor.chain(), piecesOf(text, oneLine)).run();
          return true;
        },
        handleDrop: (view, event) => {
          // What is dragged within the text is only moved.
          if (view.dragging) return false;
          const text = event.dataTransfer?.getData("text/plain") ?? "";
          const at = view.posAtCoords({ left: event.clientX, top: event.clientY });
          // As with a paste, what has no text leaves it as it is: a page's HTML would be taken for the tooltip's own.
          if (text && at) putIn(editor.chain().focus(at.pos), piecesOf(text, oneLine)).run();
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
    const chain = this.#editor?.chain().focus(this.#entered ? null : "end");
    if (chain) putIn(chain, [pieceOf(code)]).run();
  }

  // The list of a `/`.

  /** Puts a value of the list in, in the place of the `/` and what follows it. */
  pick(at: number): void {
    const { list } = this;
    const value = list?.values[at];
    if (!list || !value) return;
    this.list = null;
    const { from, to } = list;
    const chain = this.#editor?.chain().focus().setTextSelection({ from, to });
    if (chain) putIn(chain, [pieceOf(value.code)]).run();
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
        break;
      case "ArrowUp":
        this.choose((list.chosen + length - 1) % length);
        break;
      case "Enter":
      case "Tab":
        this.pick(list.chosen);
        break;
      case "Escape":
        this.closeList();
        break;
      default:
        return false;
    }
    // The dialog under the list would close at Esc, and at Tab take the cursor out of the text.
    event.stopPropagation();
    return true;
  }

  // The text.

  #content() {
    return documentOf(piecesOf(this.#markup));
  }

  #markupOf(nodes: Parameters<typeof piecesIn>[0]): string {
    return markupOf(piecesIn(nodes), this.#lineBreak);
  }

  #extensions() {
    const { oneLine, limit } = this.#host;
    return [
      OneParagraph,
      Paragraph,
      Text,
      HardBreak,
      UndoRedo,
      Color,
      placeholder((code) => this.#chipOf(code)),
      lineKeys(oneLine ? null : (chain) => putIn(chain, [{ type: "break" }])),
      longest(limit, (document) => this.#markupOf([document])),
      slashKeys({
        update: (view) => this.#listAt(view),
        key: (event) => this.#keyInList(event),
      }),
    ];
  }
}

const pieceOf = (code: string): Piece => ({ type: "placeholder", code, color: null });

/** Puts pieces in the place of what is selected. Those without a colour get the one that a letter typed there would. */
function putIn(chain: ChainedCommands, pieces: Piece[]): ChainedCommands {
  return chain.command(({ tr, commands }) => commands.insertContent(inlineOf(pieces, colorAt(tr))));
}

function colorAt({ selection, storedMarks }: Transaction): string | null {
  const { $from: from, $to: to, empty } = selection;
  const marks = storedMarks ?? (empty ? from.marks() : from.marksAcross(to));
  return marks?.find(({ type }) => type.name === colorMark)?.attrs.color ?? null;
}
