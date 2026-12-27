import { expect, it } from "vitest";
import { aiRules } from "../bridge/index.ts";
import { quantities, quantityFrom, quantityOf, quantityText, townName, towns } from "./texts.ts";

it("tells apart the ways to say how many units are in a group", () => {
  const all = aiRules.allUnits;
  const lines = {
    all: [all, all],
    fixed: [3, 3],
    atLeast: [2, all],
    range: [0, 3],
    allBut: [all, 5],
  };
  const told = quantities.map((way) => {
    const [min = 0, max = 0] = lines[way];
    return [quantityOf({ min, max }), quantityText({ min, max })];
  });
  expect(told).toEqual([
    ["all", "All"],
    ["fixed", "3"],
    ["atLeast", "At least 2"],
    ["range", "0–3"],
    ["allBut", "All but 5"],
  ]);
});

it("keeps the numbers there are when another way is picked, and gives that way", () => {
  const all = aiRules.allUnits;
  expect(quantityFrom({ min: 3, max: 3 }, "range")).toEqual({ min: 3, max: 4 });
  expect(quantityFrom({ min: all, max: 5 }, "atLeast")).toEqual({ min: 5, max: all });
  expect(quantityFrom({ min: 2, max: 6 }, "allBut")).toEqual({ min: all, max: 6 });
  for (const from of quantities) {
    const line = quantityFrom({ min: 2, max: 6 }, from);
    for (const to of quantities) expect(quantityOf(quantityFrom(line, to))).toBe(to);
  }
});

it("makes no range that goes over what the core takes", () => {
  const { mostUnits, allUnits } = aiRules;
  const range = { min: mostUnits - 1, max: mostUnits };
  expect(quantityFrom({ min: mostUnits, max: mostUnits }, "range")).toEqual(range);
  expect(quantityFrom({ min: allUnits, max: mostUnits }, "range")).toEqual(range);
});

it("has a name for every town, and no two the same", () => {
  expect([-1, 0, 3, -3, -4].map(townName)).toEqual([
    "Any Town",
    "Main Town",
    "Expansion 3",
    "Mine 1",
    "Mine 2",
  ]);
  expect(new Set(towns.map(({ name }) => name)).size).toBe(towns.length);
  expect(towns).toHaveLength(2 + 2 * aiRules.mostTowns);
});
