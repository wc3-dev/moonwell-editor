import { describe, expect, it } from "vitest";
import { codeOf, formsFor, type Placeholder, placeholderOf, shownAs } from "./placeholders.ts";

describe("a placeholder", () => {
  it("is an id, a key, a level and how the number shows", () => {
    const all: [string, Placeholder][] = [
      ["<AHhb,Dur2>", { id: "AHhb", key: "Dur", level: 2, form: "" }],
      ["<A000,DataA1,%>", { id: "A000", key: "DataA", level: 1, form: "%" }],
      ["<A000,DataA13,.>", { id: "A000", key: "DataA", level: 13, form: "." }],
      ["<h000,realHP>", { id: "h000", key: "realHP", level: 0, form: "" }],
    ];
    for (const [code, placeholder] of all) {
      expect(placeholderOf(code)).toEqual(placeholder);
      expect(codeOf(placeholder)).toBe(code);
    }
    expect(placeholderOf("not one")).toBeNull();
  });
});

describe("a value in a text", () => {
  it("shows as the game was seen to show it", () => {
    expect(["0.11", "1.5", "30.00"].map((value) => shownAs(value))).toEqual(["0", "1", "30"]);
    expect(["0.11", "0.55"].map((value) => shownAs(value, "%"))).toEqual(["11", "55"]);
    expect(["0.125", "0.33", "1.5", "13"].map((value) => shownAs(value, "."))).toEqual([
      "0.1",
      "0.3",
      "1.5",
      "13",
    ]);
  });

  it("stays as it is when it is no number", () => {
    expect([shownAs("abc"), shownAs("", ".")]).toEqual(["abc", ""]);
  });

  it("is offered whole when it is, and else with a decimal and as a percentage", () => {
    expect(["13", "abc", "", undefined].map(formsFor)).toEqual([[""], [""], [""], [""]]);
    expect(formsFor("0.25")).toEqual([".", "%"]);
  });
});
