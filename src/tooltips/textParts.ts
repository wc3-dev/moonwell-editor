/** What a text of a tooltip is made of in TipTap, and what its keys do. */
import { type ChainedCommands, Extension, Mark, Node } from "@tiptap/core";
import Document from "@tiptap/extension-document";
import { isHistoryTransaction } from "@tiptap/pm/history";
import { Plugin } from "@tiptap/pm/state";
import type { EditorView } from "@tiptap/pm/view";
import type { Chip } from "./chips.ts";
import { colorMark, placeholderNode } from "./document.ts";
import { cssColor } from "./markup.ts";

const inlineChip =
  "mx-px inline-block cursor-default rounded-ui border border-current/40 bg-white/10 px-1 align-baseline text-[0.85em] leading-tight";

/** All of the text is one paragraph, whose lines are breaks in it. */
export const OneParagraph = Document.extend({ content: "paragraph" });

export const Color = Mark.create({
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

/**
 * A placeholder, as a chip that says what `chipOf` has it say. It is not selected by itself: the cursor goes past it, and a key
 * would replace it.
 */
export function placeholder(chipOf: (code: string) => Chip) {
  return Node.create({
    name: placeholderNode,
    group: "inline",
    inline: true,
    atom: true,
    selectable: false,
    addAttributes: () => ({ code: { default: "" } }),
    parseHTML: () => [
      { tag: "span[data-code]", getAttrs: ({ dataset }) => ({ code: dataset.code }) },
    ],
    renderHTML: ({ node }) => {
      const code = String(node.attrs.code);
      const { label, title } = chipOf(code);
      const chip = { "data-code": code, title, class: inlineChip, contenteditable: "false" };
      return ["span", chip, label];
    },
    renderText: ({ node }) => String(node.attrs.code),
  });
}

/**
 * Has Enter start a line, or do nothing in a text of one line.
 * @param putBreak Puts the break in; null for a text of one line.
 */
export function lineKeys(putBreak: ((chain: ChainedCommands) => ChainedCommands) | null) {
  return Extension.create({
    name: "lines",
    priority: 1000,
    addKeyboardShortcuts() {
      const start = () => !putBreak || putBreak(this.editor.chain()).scrollIntoView().run();
      return { Enter: start, "Shift-Enter": start, "Mod-Enter": start };
    },
  });
}

/**
 * Refuses what would make the markup longer than so many characters; null for any number. World Editor's box takes no more
 * either (mdlsvensson, 2026-10-29). A text that is too long already can be shortened, and that undone.
 */
export function longest(limit: number | null, markupOf: (document: object) => string) {
  const lengthOf = (document: { toJSON: () => unknown }) =>
    markupOf(document.toJSON() as object).length;
  return Extension.create({
    name: "limit",
    addProseMirrorPlugins: () => [
      new Plugin({
        filterTransaction: (transaction, { doc }) => {
          if (!limit || !transaction.docChanged || isHistoryTransaction(transaction)) return true;
          const length = lengthOf(transaction.doc);
          return length <= limit || length <= lengthOf(doc);
        },
      }),
    ],
  });
}

/** Follows the text for the list of a `/`, whose keys come before those that start a line: Enter puts in the value chosen. */
export function slashKeys(list: {
  update(view: EditorView): void;
  /** True for a key that it takes. */
  key(event: KeyboardEvent): boolean;
}) {
  return Extension.create({
    name: "slash",
    priority: 1100,
    addProseMirrorPlugins: () => [
      new Plugin({
        view: () => ({ update: (view) => list.update(view) }),
        props: { handleKeyDown: (_, event) => list.key(event) },
      }),
    ],
  });
}
