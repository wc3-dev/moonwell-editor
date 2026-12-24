import { ensureSyntaxTree } from "@codemirror/language";
import { EditorState } from "@codemirror/state";
import { highlightTree, tagHighlighter, tags } from "@lezer/highlight";
import { describe, expect, it } from "vitest";
import type { MapLanguage } from "../bridge/index.ts";
import { codeTokens } from "../settings/index.ts";
import { languages, scriptColors } from "./scriptLanguages.ts";

const named = tagHighlighter([
  { tag: tags.keyword, class: "keyword" },
  { tag: tags.string, class: "string" },
  { tag: tags.comment, class: "comment" },
  { tag: tags.number, class: "number" },
]);

/** The pieces of a script the language gives this style. */
function styled(language: MapLanguage, doc: string, style: string): string[] {
  const state = EditorState.create({ doc, extensions: [languages[language]] });
  const tree = ensureSyntaxTree(state, doc.length, 1000);
  if (!tree) throw new Error("not parsed");
  const found: string[] = [];
  highlightTree(tree, named, (from, to, classes) => {
    if (classes === style) found.push(doc.slice(from, to));
  });
  return found;
}

describe("a script box", () => {
  it.each([
    ["jass", 'local string s = "a" // c', "// c"],
    ["lua", 'local s = "a" -- c', "-- c"],
  ] as const)("reads %s", (language, doc, comment) => {
    expect(styled(language, doc, "keyword")).toEqual(["local"]);
    expect(styled(language, doc, "string")).toEqual(['"a"']);
    expect(styled(language, doc, "comment")).toEqual([comment]);
  });

  it("takes every colour from the code theme, so a script follows the one chosen", () => {
    for (const { color } of scriptColors) {
      expect(codeTokens).toContain(color?.match(/^var\(--code-(.+)\)$/)?.[1]);
    }
  });
});
