import { describe, expect, it } from "vitest";
import type { ParameterChoices } from "../bridge/index.ts";
import { bare, matchOf, offersOf, typedIn } from "./offers.ts";
import { callOf, choicesOf, parameterOf } from "./testing.ts";

const texts = (more: Partial<ParameterChoices>, text: string, held = parameterOf("0/p0")) =>
  offersOf(held, choicesOf(more), text, []).offers.map((offer) => offer.text);

describe("what a value can be", () => {
  it("is found by the beginnings of its words, what is said in full and first before the rest", () => {
    const variables = ["Unit of Wave", "Wave", "Waves left"].map((value) => ({
      value,
      text: value,
    }));
    expect(texts({ variables }, "wave")).toEqual(["Wave", "Waves left", "Unit of Wave"]);
    expect(texts({ variables }, "wa le")).toEqual(["Waves left"]);
    expect(texts({ variables }, "x")).toEqual([]);
  });

  it("is found by the title of a function too, which gives nothing here when it is empty", () => {
    const functions = [
      callOf("A", "Event Response - Sold Unit", "Unit that was sold", true),
      callOf("B", "Unit - Sold Hero", "Sold hero"),
    ];
    const { offers } = offersOf(parameterOf("0/p0"), choicesOf({ functions }), "sold", []);
    expect(offers.map(({ value, group }) => [value?.value, group])).toEqual([
      ["B", "function"],
      ["A", "empty"],
    ]);
  });

  it("goes by the title of a function that reads the same as others, for want of words of its own", () => {
    const functions = [
      callOf("A", "Unit - Unit Comparison", "[Value] [Operator] [Value]"),
      callOf("B", "Player - Owner of Unit", "Owner of [Unit]"),
    ];
    expect(texts({ functions }, "")).toEqual(["Unit Comparison", "Owner of [Unit]"]);
  });

  it("does not all show while nothing is typed", () => {
    const presets = Array.from({ length: 70 }, (_, at) => ({ value: `${at}`, text: `No ${at}` }));
    const { offers, more } = offersOf(parameterOf("0/p0"), choicesOf({ presets }), "", []);
    expect([offers.length, more]).toEqual([60, { preset: 10 }]);
    expect(texts({ presets }, "69")).toEqual(["No 69"]);
  });
});

describe("what is typed for a value", () => {
  const number = (whole: boolean) => ({ whole, angle: false, least: null, most: null });
  const as = (more: Partial<ParameterChoices>, text: string, now = "") =>
    typedIn(choicesOf({ value: true, ...more }), text, now);

  it("is any text, or for a number one or a sum", () => {
    expect(as({}, "Hello there")).toBe("Hello there");
    expect(as({ number: number(false) }, "1.5 * 2")).toBe("3");
    expect(as({ number: number(true) }, "2.6")).toBe("3");
    expect(as({ number: number(false) }, "-kill")).toBeNull();
    expect(as({ number: number(false) }, "")).toBeNull();
  });

  it("can be an object's id in single quotes for a whole number", () => {
    expect(as({ number: number(true) }, "'hfoo' ")).toBe("'hfoo'");
    expect(as({ number: number(true) }, "hfoo")).toBeNull();
    expect(as({ number: number(true) }, "'hfo'")).toBeNull();
    expect(as({ number: number(false) }, "'hfoo'")).toBeNull();
  });

  it("is nothing where none can be typed, or an object is looked for", () => {
    expect(as({ value: false }, "3")).toBeNull();
    expect(as({ object: "unit" }, "hfoo")).toBeNull();
  });
});

describe("a text", () => {
  it("loses the parentheses that are around the whole of it", () => {
    const owner = { kind: "function", text: "(Owner of (Triggering unit))" } as const;
    expect(bare(owner)).toBe("Owner of (Triggering unit)");
    expect(bare({ kind: "preset", text: "Player 1 (Red)" })).toBe("Player 1 (Red)");
    const text = "(Hint) Press ESC (skip)";
    expect(bare({ kind: "value", text })).toBe(text);
  });

  it("matches no words as well as any other does", () => {
    expect(matchOf("Wave", [])).toBe(1);
    expect(matchOf("Wave", ["wave"])).toBeGreaterThan(matchOf("Wave", ["wa"]));
  });
});
