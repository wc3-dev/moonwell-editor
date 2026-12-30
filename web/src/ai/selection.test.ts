import { expect, it } from "vitest";
import { followed } from "./selection.ts";

/** Where the lines at these places are once the list is another one, a letter to a line. */
const goes = (lines: number[], before: string, now: string) =>
  followed({ spot: "", lines, at: lines[0] ?? 0, lead: 0 }, [...before], [...now]).lines;

it("goes along with the lines when others come, go or move", () => {
  expect(goes([1], "ABC", "ABC")).toEqual([1]);
  expect(goes([1], "ABC", "XABC")).toEqual([2]);
  expect(goes([2], "ABC", "AC")).toEqual([1]);
  expect(goes([1], "BAC", "ABC")).toEqual([0]);
  expect(goes([0, 1], "CDAB", "ABCD")).toEqual([2, 3]);
});

it("lets go of a line that is gone, also when the next one is like it", () => {
  expect(goes([1], "AXB", "AB")).toEqual([]);
  expect(goes([1, 2], "AXB", "AB")).toEqual([1]);
  expect(goes([1], "AABA", "ABA")).toEqual([]);
});

it("stays with a line that has other values, also when it moves too", () => {
  expect(goes([1], "ABC", "AXC")).toEqual([1]);
  expect(goes([0], "BAC", "AXC")).toEqual([1]);
});

it("has the arrows go on from the line that they went from", () => {
  const selected = { spot: "", lines: [1, 2], at: 2, lead: 1 };
  expect(followed(selected, [..."ABCD"], [..."XABCD"])).toMatchObject({ at: 3, lead: 2 });
  expect(followed(selected, [..."ABCD"], [..."ABD"])).toMatchObject({ lines: [1], at: 1, lead: 1 });
});
