import { describe, expect, it } from "vitest";
import type { PlaceType } from "../bridge.gen.ts";
import { crowded, type Standing, seeded, snapped, spotOf, spotsIn } from "./placing.ts";

const tree: PlaceType = {
  name: "Tree",
  minScale: 0.8,
  maxScale: 1.2,
  fixedFacing: 270,
  cellsX: 4,
  cellsY: 4,
  samples: Array.from({ length: 5 }, () => ({}) as PlaceType["samples"][number]),
};
const rock: PlaceType = { ...tree, fixedFacing: -1, cellsX: 0, cellsY: 0 };
const standing: Standing = {
  facing: 90,
  randomFacing: false,
  scaling: "all",
  scale: 2,
  variation: null,
};

describe("the grid", () => {
  it("puts an even picture on the 64 lines and an odd one between them, as the app does", () => {
    expect(snapped(70, 100, 4, 4, 0)).toEqual([64, 128]);
    expect(snapped(70, 100, 2, 2, 0)).toEqual([96, 96]);
    expect(snapped(-10, -70, 2, 2, 0)).toEqual([-32, -96]);
  });

  it("lies turned at 0 and 180 degrees", () => {
    expect(snapped(70, 100, 2, 4, 90)).toEqual([96, 128]);
    expect(snapped(70, 100, 2, 4, 180)).toEqual([64, 96]);
  });

  it("leaves a type without a picture where it is put", () => {
    expect(snapped(70.5, 100, 0, 0, 0)).toEqual([70.5, 100]);
  });
});

describe("how a new thing stands", () => {
  it("keeps the facing its type has, else the one set or one by chance", () => {
    expect(spotOf(tree, standing, 0, 0).facing).toBe(270);
    expect(spotOf(rock, standing, 0, 0).facing).toBe(90);
    expect(spotOf(rock, { ...standing, randomFacing: true }, 0, 0, () => 0.5).facing).toBe(180);
  });

  it("scales by chance between its type's least and most, along the axes asked", () => {
    const sizes = (scaling: Standing["scaling"]) => {
      const spot = spotOf(rock, { ...standing, scaling }, 0, 0, () => 0);
      return [spot.scaleX, spot.scaleY, spot.scaleZ];
    };
    expect(sizes("all")).toEqual([0.8, 0.8, 0.8]);
    expect(sizes("width")).toEqual([0.8, 0.8, 2]);
    expect(sizes("height")).toEqual([2, 2, 0.8]);
    expect(sizes("set")).toEqual([2, 2, 2]);
    const [x, y, z] = [...Array(3)].map((_, at) => {
      const spot = spotOf(rock, { ...standing, scaling: "each" }, 0, 0, seeded(3));
      return [spot.scaleX, spot.scaleY, spot.scaleZ][at];
    });
    expect(new Set([x, y, z]).size).toBe(3);
  });

  it("takes the variation set, or any of its type's", () => {
    expect(spotOf(rock, { ...standing, variation: 2 }, 0, 0).variation).toBe(2);
    expect(spotOf(rock, { ...standing, variation: 9 }, 0, 0).variation).toBe(4);
    expect(spotOf(rock, standing, 0, 0, () => 0.99).variation).toBe(4);
  });
});

describe("a brush of things", () => {
  it("is one at size 1, and a grid of them above", () => {
    expect(spotsIn(tree, standing, 0, 0, "Square", 1)).toHaveLength(1);
    const square = spotsIn(tree, standing, 0, 0, "Square", 2);
    expect(square).toHaveLength(9);
    expect(new Set(square.map((spot) => `${spot.x},${spot.y}`)).size).toBe(9);
    expect(spotsIn(tree, standing, 0, 0, "Circle", 3).length).toBeLessThan(25);
  });

  it("comes out the same from the same seed", () => {
    const once = () => spotsIn(rock, standing, 0, 0, "Circle", 3, seeded(7));
    expect(once()).toEqual(once());
  });

  it("leaves out what would stand on what a drag already put", () => {
    const [first] = spotsIn(tree, standing, 0, 0, "Square", 1);
    if (!first) throw new Error("none");
    expect(crowded(tree, [first], { ...first, x: first.x + 64 })).toBe(true);
    expect(crowded(tree, [first], { ...first, x: first.x + 128 })).toBe(false);
  });
});
