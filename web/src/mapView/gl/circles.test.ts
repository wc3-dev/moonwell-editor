import { describe, expect, it } from "vitest";
import { readTerrain } from "../terrain.ts";
import { terrainBytes } from "../testing.ts";
import { acrossOf, circleCorners, pictureFor } from "./circles.ts";

/** Two by two tiles, flat but for the corner in the middle, which is 64 up, with water 30 up over the lower left tile. */
const hill = readTerrain(
  terrainBytes(
    3,
    3,
    (corner) => (corner === 4 ? 64 : 0),
    (corner) => ([0, 1, 3, 4].includes(corner) ? 30 : Number.NaN),
  ),
  0,
  0,
);

/** The corners of a circle's triangles, five numbers each. */
const cornersOf = (x: number, y: number, across: number, water = false) => {
  const numbers = circleCorners([{ x, y, across }], hill, water);
  return Array.from({ length: numbers.length / 5 }, (_, at) => [
    ...numbers.subarray(at * 5, at * 5 + 5),
  ]);
};

describe("a selection circle", () => {
  it("lies on the very triangles that the ground is drawn as, so no part of it is under the ground", () => {
    // On the upper left tile, which is split from its lower right corner, the hill, to its upper left.
    expect(cornersOf(64, 192, 72).map(([x, y, z]) => [x, y, z])).toEqual([
      [0, 128, 5],
      [128, 128, 69],
      [0, 256, 5],
      [0, 256, 5],
      [128, 128, 69],
      [128, 256, 5],
    ]);
  });

  it("goes over all the tiles it is on, its picture as large as it is", () => {
    const corners = cornersOf(128, 128, 200);
    expect(corners).toHaveLength(4 * 6);
    for (const [x = 0, y = 0, , u, v] of corners) {
      expect(u).toBeCloseTo((x - 28) / 200, 5);
      expect(v).toBeCloseTo(1 - (y - 28) / 200, 5);
    }
    // One at the map's edge goes on past it, as high as the edge is.
    expect(cornersOf(0, 192, 72).map(([x]) => x)).toContain(-128);
  });

  it("lies on the water where that shows, and never under the ground beside it", () => {
    const heights = (water: boolean) => cornersOf(64, 64, 72, water).map(([, , z]) => z);
    expect(heights(true)).toEqual([35, 35, 35, 35, 35, 69]);
    expect(heights(false)).toEqual([5, 5, 5, 5, 5, 69]);
  });

  it("is as large as its type says, else as its model is, within bounds", () => {
    const thing = { circle: 0, scaleX: 2, scaleY: 1 };
    expect(acrossOf({ ...thing, circle: 180 }, 40)).toBe(180);
    expect(acrossOf(thing, 60)).toBeCloseTo(156);
    // Round all of a small one, which would hide it else.
    expect([20, 25, 40].map((reach) => acrossOf(thing, reach))).toEqual([80, 100, 112]);
    expect([10, 9000, null].map((reach) => acrossOf(thing, reach))).toEqual([56, 1280, 80]);
  });

  it("is laid over no more tiles than the map has and a ring around them, however large its type says it is", () => {
    // A selection scale of 1000, where 1 is 72 across.
    const corners = circleCorners([{ x: 128, y: 128, across: 72_000 }], hill, false).length / 5;
    expect(corners).toBe(4 * 4 * 6);
  });

  it("has the picture the game gives one of its size", () => {
    expect([72, 100, 101, 300, 301].map(pictureFor)).toEqual([0, 0, 1, 1, 2]);
  });
});
