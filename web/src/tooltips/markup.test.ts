import { describe, expect, it } from "vitest";
import { cssColor, lineBreakOf, markupColor, markupOf, type Piece, piecesOf } from "./markup.ts";

const text = (text: string, color: string | null = null): Piece => ({ type: "text", text, color });
const placeholder = (code: string, color: string | null = null): Piece => ({
  type: "placeholder",
  code,
  color,
});
const lineBreak: Piece = { type: "break" };

describe("the pieces of a text", () => {
  it("are its colours with their alpha, its lines and its placeholders", () => {
    const markup = "Train |cffffcc00F|rootman|nCan <AHhb,Dur1> |C80FF0000<AHhb,DataA1,%>|R%";
    expect(piecesOf(markup)).toEqual([
      text("Train "),
      text("F", "ffffcc00"),
      text("ootman"),
      lineBreak,
      text("Can "),
      placeholder("<AHhb,Dur1>"),
      text(" "),
      placeholder("<AHhb,DataA1,%>", "80ff0000"),
      text("%"),
    ]);
  });

  it("have a colour that goes on over lines, and an empty line", () => {
    expect(piecesOf("a|n|nb\r\nc|cffffcc00d|Ne")).toEqual([
      text("a"),
      lineBreak,
      lineBreak,
      text("b"),
      lineBreak,
      text("c"),
      text("d", "ffffcc00"),
      lineBreak,
      text("e", "ffffcc00"),
    ]);
  });

  it("read || as a bar, and what is no code as text", () => {
    expect(piecesOf("a || b |x |cnothex <not one>")).toEqual([text("a | b |x |cnothex <not one>")]);
  });

  it("are text where a sign for less and one for more stand around a comma", () => {
    expect(piecesOf("<50% life, and |cffff0000kills|r|nwith >0 mana <a b,c> <a,b c>")).toEqual([
      text("<50% life, and "),
      text("kills", "ffff0000"),
      lineBreak,
      text("with >0 mana <a b,c> <a,b c>"),
    ]);
  });

  it("have spaces for the line breaks of a single line, in their colour", () => {
    expect(piecesOf("|cffff0000a|nb|r\nc||n", true)).toEqual([
      text("a b", "ffff0000"),
      text(" c|n"),
    ]);
  });
});

describe("markup", () => {
  it("comes back from its pieces as it was", () => {
    for (const markup of [
      "Train |cffffcc00F|rootman",
      "Line one|nLine two",
      "Line one\nLine two",
      "|cffffcc00Level 1|r - <AHhb,Dur1> seconds.",
      "|cffffcc00Level 1|r|n|nLevel 2",
      "|cffffcc00Level 1|n|nLevel 2|r",
      "Ends coloured |cff00ff00green|r",
      "",
    ]) {
      expect(markupOf(piecesOf(markup), lineBreakOf(markup))).toBe(markup);
    }
  });

  it("goes from one colour to the next without ending the first", () => {
    expect(markupOf([text("a", "ffff0000"), text("b", "ff00ff00")])).toBe(
      "|cffff0000a|cff00ff00b|r",
    );
  });

  it("has a bar that would read as a code twice", () => {
    expect(markupOf([text("a|c b|")])).toBe("a||c b||");
    expect(markupOf([text("a | b")])).toBe("a | b");
  });

  it("breaks lines as it did, or as the game's own texts do", () => {
    expect(["a|nb", "a|Nb\nc", "a\nb", "one line"].map(lineBreakOf)).toEqual([
      "|n",
      "|n",
      "\n",
      "|n",
    ]);
  });
});

it("a colour is one of CSS without its alpha, and white for none", () => {
  expect([cssColor("80ffcc00"), cssColor(null)]).toEqual(["#ffcc00", "#ffffff"]);
  expect(markupColor("#FFCC00")).toBe("ffffcc00");
});
