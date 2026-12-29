/** A text's pieces as the document of the text editor (TipTap's), and back. */
import type { JSONContent } from "@tiptap/core";
import type { Piece } from "./markup.ts";

/** What the document calls a placeholder, and the colour of a text. */
export const placeholderNode = "placeholder";
export const colorMark = "color";

/**
 * Pieces as what stands in a line of the document. Those without a colour get the one of the text `around` them. A break has the colour
 * that goes on over it, which what is typed behind it gets.
 */
export function inlineOf(pieces: readonly Piece[], around: string | null = null): JSONContent[] {
  let before = around;
  return pieces.map((piece, at): JSONContent => {
    const next = pieces.slice(at).find((piece) => piece.type !== "break");
    const after = next?.color ?? around;
    if (piece.type !== "break") before = after;
    const color = before === after ? after : null;
    const marks = color ? { marks: [{ type: colorMark, attrs: { color } }] } : {};
    if (piece.type === "break") return { type: "hardBreak", ...marks };
    return piece.type === "text"
      ? { type: "text", text: piece.text, ...marks }
      : { type: placeholderNode, attrs: { code: piece.code }, ...marks };
  });
}

/** Pieces as a document, which is one paragraph. Its lines end in hard breaks. */
export function documentOf(pieces: readonly Piece[]): JSONContent {
  const content = inlineOf(pieces);
  const paragraph = { type: "paragraph", ...(content.length > 0 ? { content } : {}) };
  return { type: "doc", content: [paragraph] };
}

/** The pieces of a document or a part of one. A second paragraph, which only a paste can bring, starts a new line. */
export function piecesIn(nodes: readonly JSONContent[]): Piece[] {
  const pieces: Piece[] = [];
  const add = (node: JSONContent) => {
    const color = node.marks?.find(({ type }) => type === colorMark)?.attrs?.color ?? null;
    const last = pieces.at(-1);
    if (node.type === "text") {
      const text = node.text ?? "";
      if (last?.type === "text" && last.color === color) last.text += text;
      else pieces.push({ type: "text", text, color });
    } else if (node.type === placeholderNode) {
      pieces.push({ type: "placeholder", code: String(node.attrs?.code), color });
    } else if (node.type === "hardBreak") {
      pieces.push({ type: "break" });
    } else {
      if (node.type === "paragraph" && last) pieces.push({ type: "break" });
      for (const child of node.content ?? []) add(child);
    }
  };
  for (const node of nodes) add(node);
  return pieces;
}
