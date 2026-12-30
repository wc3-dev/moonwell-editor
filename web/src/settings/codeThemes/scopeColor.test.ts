import { expect, it } from "vitest";
import { scopeColor } from "./scopeColor.ts";

const rule = (scope: string | string[], foreground?: string) => ({
  scope,
  settings: foreground ? { foreground } : {},
});

it("is the rule's that names most of the scope, whatever its place", () => {
  const rules = [rule("keyword.control", "#111"), rule("keyword", "#222")];
  expect(scopeColor(rules, "keyword.control.flow", "#000")).toBe("#111");
  expect(scopeColor(rules, "keyword.operator", "#000")).toBe("#222");
});

it("is the later rule's of two that name as much", () => {
  const rules = [rule("string", "#111"), rule(["comment", "string"], "#222")];
  expect(scopeColor(rules, "string.quoted", "#000")).toBe("#222");
});

it("reads scopes in one text, and passes over a rule with no colour", () => {
  const rules = [rule("comment, string", "#111"), rule("string.quoted")];
  expect(scopeColor(rules, "string.quoted", "#000")).toBe("#111");
});

it("is the other colour when no rule names the scope, and a word's start is no name of it", () => {
  expect(scopeColor([rule("key", "#111")], "keyword", "#000")).toBe("#000");
});
