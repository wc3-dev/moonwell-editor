import { describe, expect, it } from "vitest";
import { readTerrain } from "../terrain.ts";
import { regionMark, terrainBytes } from "../testing.ts";
import { paintOf } from "./regions.ts";

/** Two by two tiles, eight by eight cells, from -128, -128. */
const terrain = readTerrain(
  terrainBytes(3, 3, () => 0),
  -128,
  -128,
);
const paint = (regions: Parameters<typeof paintOf>[0], chosen: number[] = []) =>
  paintOf(regions, new Set(chosen), terrain);

/** The places in the list of the regions of a cell, the lowest first. */
function at(made: ReturnType<typeof paint>, column: number, row: number): number[] {
  if (!made) return [];
  const start = (row * made.columns + column) * 4;
  return [...made.cells.subarray(start, start + 4)].filter((place) => place > 0);
}

describe("the regions for the card", () => {
  const large = regionMark({ left: -96, bottom: -128, right: 32, top: 0, color: 0xff8000 });
  const small = regionMark({ number: 2, left: -64, bottom: -96, right: 0, top: -32, color: 0 });

  it("are in the cells they cover, with their edges from the map's corner and their colours", () => {
    const made = paint([large]);
    expect([made?.columns, made?.rows, made?.count]).toEqual([8, 8, 1]);
    const covered = [
      [1, 0],
      [4, 3],
      [0, 0],
      [5, 0],
      [4, 4],
    ].map(([column = 0, row = 0]) => at(made, column, row).length);
    expect(covered).toEqual([1, 1, 0, 0, 0]);
    const [left, bottom, right, top, red, green, blue, isChosen] = made?.list ?? [];
    expect([left, bottom, right, top]).toEqual([32, 0, 160, 128]);
    expect([red, green, blue, isChosen]).toEqual([1, expect.closeTo(128 / 255), 0, 0]);
  });

  it("lie over each other, a smaller one over a larger one and one that is chosen over both", () => {
    // The first in the list is the lowest.
    for (const [chosen, number] of [
      [[], 0],
      [[1], 1],
    ] as const) {
      const made = paint([small, large], [...chosen]);
      expect(at(made, 2, 1)).toEqual([1, 2]);
      expect([...(made?.list.subarray(number * 4, number * 4 + 4) ?? [])]).toEqual([
        32, 0, 160, 128,
      ]);
    }
  });

  it("lose the lowest where more lie over each other than show", () => {
    const pile = Array.from({ length: 6 }, (_, number) => ({ ...small, number }));
    expect(at(paint(pile), 2, 1)).toEqual([3, 4, 5, 6]);
  });

  it("keep to the map, and are none without regions", () => {
    const wide = regionMark({ left: -512, bottom: -512, right: 512, top: 512 });
    const made = paint([wide]);
    expect([at(made, 0, 0), at(made, 7, 7), made?.cells.length]).toEqual([[1], [1], 256]);
    expect(paint([])).toBeNull();
  });
});
