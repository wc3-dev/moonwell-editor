import { expect, it } from "vitest";
import { documentOf, inlineOf, piecesIn } from "./document.ts";
import { markupOf, piecesOf } from "./markup.ts";

it("a text is a document of one paragraph, and the same text again", () => {
  const markup = "Train |cffffcc00F|rootman|nCan <AHhb,Dur1> |c80ff0000<AHhb,DataA1,%>|r%";
  const document = documentOf(piecesOf(markup));
  expect(document.content?.[0]?.content?.slice(0, 4)).toEqual([
    { type: "text", text: "Train " },
    { type: "text", text: "F", marks: [{ type: "color", attrs: { color: "ffffcc00" } }] },
    { type: "text", text: "ootman" },
    { type: "hardBreak" },
  ]);
  expect(markupOf(piecesIn([document]))).toBe(markup);
});

it("an empty text is an empty paragraph", () => {
  expect(documentOf([])).toEqual({ type: "doc", content: [{ type: "paragraph" }] });
  expect(piecesIn([documentOf([])])).toEqual([]);
});

it("text of one colour is one piece, and a new paragraph a new line", () => {
  const pieces = piecesIn([
    {
      type: "paragraph",
      content: [
        { type: "text", text: "a" },
        { type: "text", text: "b" },
      ],
    },
    { type: "paragraph", content: inlineOf([{ type: "text", text: "c", color: "ff00ff00" }]) },
  ]);
  expect(markupOf(pieces)).toBe("ab|n|cff00ff00c|r");
});
