import { describe, expect, it } from "vitest";
import {
  holding,
  newGroup,
  newLine,
  percentLeft,
  withAt,
  withoutPosition,
  withPosition,
} from "./chances.ts";

const group = {
  positions: ["unit" as const, "item" as const],
  lines: [
    { percent: 60, ids: ["hfoo", "ratc"] },
    { percent: 30, ids: ["hkni", ""] },
  ],
};

describe("a random group", () => {
  it("begins with one line of one position", () => {
    expect(newGroup(3, "Camp")).toEqual({
      number: 3,
      name: "Camp",
      positions: ["unit"],
      lines: [{ percent: 100, ids: [""] }],
    });
  });

  it("has a type in every line for each of its positions", () => {
    const more = withPosition(group);
    expect(more.positions).toEqual(["unit", "item", "unit"]);
    expect(more.lines.map(({ ids }) => ids)).toEqual([
      ["hfoo", "ratc", ""],
      ["hkni", "", ""],
    ]);
    expect(withoutPosition(group, 0).lines.map(({ ids }) => ids)).toEqual([["ratc"], [""]]);
  });

  it("empties a position that is to hold something else", () => {
    const other = holding(group, 0, "building");
    expect(other.positions).toEqual(["building", "item"]);
    expect(other.lines.map(({ ids }) => ids)).toEqual([
      ["", "ratc"],
      ["", ""],
    ]);
  });

  it("gives a new line what is left of the chances", () => {
    expect(newLine(group)).toEqual({ percent: 10, ids: ["", ""] });
    const full = { ...group, lines: [{ percent: 120, ids: ["", ""] }] };
    expect(percentLeft(full.lines)).toBe(-20);
    expect(newLine(full).percent).toBe(0);
  });
});

it("changes one of a list and leaves the others", () => {
  const list = [
    { id: "a", percent: 1 },
    { id: "b", percent: 2 },
  ];
  expect(withAt(list, 1, { percent: 5 })).toEqual([list[0], { id: "b", percent: 5 }]);
});
