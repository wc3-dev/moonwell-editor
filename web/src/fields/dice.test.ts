import { describe, expect, it } from "vitest";
import { parseRange, rangeOf, rangeText, type Total, totalsOf, valuesFor } from "./dice.ts";
import { fieldOf } from "./testing.ts";

const attack = (base: string, dice: string, sides: string) => [
  fieldOf({ id: "ua1b", label: "Attack 1 - Damage Base", value: base }),
  fieldOf({ id: "ua1d", label: "Attack 1 - Damage Number of Dice", value: dice }),
  fieldOf({ id: "ua1s", label: "Attack 1 - Damage Sides per Die", value: sides }),
];
const total = (base: string, dice: string, sides: string) =>
  totalsOf(attack(base, dice, sides))[0] as Total;
/** What a total has after it was made to roll a range. */
function rolling(before: Total, min: number, max: number): Total {
  const now = { ...before };
  for (const { field, value } of valuesFor(before, { min, max })) {
    for (const part of ["base", "dice", "sides"] as const) {
      if (now[part].id === field.id) now[part] = { ...field, value };
    }
  }
  return now;
}
const values = ({ base, dice, sides }: Total) =>
  [base, dice, sides].map((field) => Number(field.value));

describe("a total of dice", () => {
  it("is what its base is called, and none without all three fields", () => {
    expect(total("11", "1", "2").label).toBe("Attack 1 - Damage");
    const bounty = [
      fieldOf({ id: "ubba", label: "Gold Bounty Awarded - Base" }),
      fieldOf({ id: "ubdi" }),
      fieldOf({ id: "ubsi" }),
    ];
    expect(totalsOf(bounty)[0]?.label).toBe("Gold Bounty Awarded");
    expect(totalsOf(attack("11", "1", "2").slice(1))).toEqual([]);
  });

  it("rolls each die from 1 to its sides, on top of the base", () => {
    expect(rangeOf(total("11", "1", "2"))).toEqual({ min: 12, max: 13 });
    expect(rangeOf(total("20", "3", "6"))).toEqual({ min: 23, max: 38 });
    expect(rangeOf(total("5", "0", "6"))).toEqual({ min: 5, max: 5 });
    expect(rangeOf(total("5", "2", "0"))).toEqual({ min: 5, max: 5 });
    expect(rangeOf(total("", "", ""))).toEqual({ min: 0, max: 0 });
  });
});

describe("a range", () => {
  it("is written as the game does", () => {
    expect(rangeText({ min: 12, max: 13 })).toBe("12 - 13");
    expect(rangeText({ min: 7, max: 7 })).toBe("7");
  });

  it("can be typed with or without spaces, with a dash or to, or as one number", () => {
    for (const text of ["10 - 39", "10-39", "10 to 39", "10 — 39"]) {
      expect(parseRange(text), text).toEqual({ min: 10, max: 39 });
    }
    expect(parseRange(" 15 ")).toEqual({ min: 15, max: 15 });
    expect(parseRange("-5 - 3")).toEqual({ min: -5, max: 3 });
  });

  it("is not any other text, nor one that runs backwards", () => {
    for (const text of ["ten", "12 - ", "1.5", "39 - 10", ""]) {
      expect(parseRange(text), text).toBeNull();
    }
  });
});

describe("a total made to roll a range", () => {
  it("keeps the dice it has when they can roll it", () => {
    expect(values(rolling(total("11", "1", "2"), 10, 39))).toEqual([9, 1, 30]);
    expect(values(rolling(total("0", "3", "1"), 23, 38))).toEqual([20, 3, 6]);
  });

  it("takes fewer dice when they cannot", () => {
    // 4 dice cannot spread over 6, and 3 can.
    expect(values(rolling(total("0", "4", "4"), 10, 16))).toEqual([7, 3, 3]);
  });

  it("has dice of one side for one number, and a die where it had none", () => {
    expect(values(rolling(total("1", "2", "3"), 15, 15))).toEqual([13, 2, 1]);
    expect(values(rolling(total("1", "0", "0"), 4, 9))).toEqual([3, 1, 6]);
  });

  it("stays within World Editor's limits, whose least base is 0", () => {
    expect(values(rolling(total("11", "1", "2"), 0, 0))).toEqual([0, 0, 0]);
    expect(values(rolling(total("11", "8", "3"), 5, 5))).toEqual([5, 0, 0]);
    expect(values(rolling(total("20", "2", "6"), 1, 5))).toEqual([0, 1, 5]);
  });

  it("always rolls it", () => {
    for (const [min, max, dice] of [
      [1, 100, 3],
      [12, 13, 1],
      [-4, 8, 5],
      [50, 50, 0],
      [0, 0, 1],
      [2, 9, 6],
    ] as const) {
      expect(rangeOf(rolling(total("1", String(dice), "7"), min, max))).toEqual({ min, max });
    }
  });

  it("changes only the fields that differ, and none when it rolls it already", () => {
    const footman = total("11", "1", "2");
    const changed = valuesFor(footman, { min: 12, max: 20 });
    expect(changed.map(({ field, value }) => [field.id, value])).toEqual([["ua1s", "9"]]);
    expect(valuesFor(footman, { min: 12, max: 13 })).toEqual([]);
  });
});
