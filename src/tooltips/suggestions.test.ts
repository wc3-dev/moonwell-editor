import { describe, expect, it } from "vitest";
import type { Source } from "./source.ts";
import { askedAfterSlash, suggest } from "./suggestions.ts";

const fireBolt: Source = {
  ids: ["A000", "AHtb"],
  name: "",
  levels: 3,
  values: [
    { key: "Dur", name: "Duration", leveled: true },
    { key: "DataA", name: "Damage", leveled: true },
  ],
  numbers: new Map([
    ["dur1", "5"],
    ["dur2", "7"],
    ["dataa1", "0.25"],
    ["dataa2", "40"],
  ]),
};
const claws: Source = {
  ids: ["AIat"],
  name: "Attack Bonus",
  levels: 1,
  values: [{ key: "DataA", name: "Attack Bonus", leveled: true }],
  numbers: new Map([["dataa1", "3"]]),
};

describe("a /", () => {
  it("asks for values when it starts a word, with what follows it up to the cursor", () => {
    expect(
      ["/", "Deals /dur", "Lasts\n/data%", "Lasts /data.", "\uFFFC/co"].map(askedAfterSlash),
    ).toEqual(["", "dur", "data%", "data.", "co"]);
  });

  it("is a / in a word, and once the cursor has left it", () => {
    expect(["1/2", "/dur ", "no slash"].map(askedAfterSlash)).toEqual([null, null, null]);
  });
});

describe("what it lists", () => {
  const codes = (asked: string, level = 1) =>
    suggest([fireBolt, claws], asked, level).map(({ code }) => code);

  it("is every value at the level that shows, or the highest the object has", () => {
    expect(suggest([fireBolt, claws], "", 2)).toEqual([
      { code: "<A000,Dur2>", name: "Duration", owner: "", shown: "7" },
      { code: "<A000,DataA2>", name: "Damage", owner: "", shown: "40" },
      { code: "<AIat,DataA1>", name: "Attack Bonus", owner: "Attack Bonus", shown: "3" },
    ]);
  });

  it("is a value that is not whole with a decimal and as a percentage", () => {
    expect(suggest([fireBolt], "damage", 1).map(({ code, shown }) => [code, shown])).toEqual([
      ["<A000,DataA1,.>", "0.2"],
      ["<A000,DataA1,%>", "25"],
    ]);
  });

  it("is narrowed by the key, the name or the object, and has the level and the form typed", () => {
    expect(codes("dam%")).toEqual(["<A000,DataA1,%>"]);
    expect(codes("dam2.")).toEqual(["<A000,DataA2,.>"]);
    expect(codes("dur3")).toEqual(["<A000,Dur3>"]);
    expect(codes("aiat")).toEqual(["<AIat,DataA1>"]);
    expect(codes("zzz")).toEqual([]);
  });

  it("is the values of the object whose id is typed, also when that ends in digits", () => {
    const source = (id: string, name: string): Source => ({ ...claws, ids: [id], name, levels: 3 });
    const sources = [source("A000", "Blizzard"), source("A001", "Storm of A001")];
    const listed = (asked: string) => suggest(sources, asked, 1).map(({ code }) => code);
    expect(listed("A001")).toEqual(["<A001,DataA1>"]);
    expect(listed("a0002%")).toEqual(["<A000,DataA2,%>"]);
    expect(listed("A00")).toHaveLength(2);
  });

  it("is a unit's values without a level", () => {
    const footman: Source = {
      ids: ["hfoo"],
      name: "",
      levels: 0,
      values: [
        { key: "realHP", name: "Hit Points", leveled: false },
        { key: "mindmg1", name: "Damage - Lowest", leveled: false },
      ],
      numbers: new Map([
        ["realhp", "420"],
        ["mindmg1", "12"],
      ]),
    };
    expect(suggest([footman], "", 3).map(({ code, shown }) => [code, shown])).toEqual([
      ["<hfoo,realHP>", "420"],
      ["<hfoo,mindmg1>", "12"],
    ]);
  });
});
