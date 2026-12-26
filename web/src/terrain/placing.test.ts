import { describe, expect, it } from "vitest";
import type { PlacedThing, PlaceType } from "../bridge/index.ts";
import { crowded, ghostOf, type Standing, seeded, snapped, spotAt, spotsUnder } from "./placing.ts";

const tree: PlaceType = {
  name: "Tree",
  leastScale: 0.8,
  mostScale: 1.2,
  fixedFacing: 270,
  cellsX: 4,
  cellsY: 4,
  samples: Array.from({ length: 5 }, (_, variation) => ({
    ...({ variation } as PlacedThing),
    z: 10,
    scaleX: 1,
    scaleY: 1,
    scaleZ: 2,
  })),
};
const rock: PlaceType = { ...tree, fixedFacing: -1, cellsX: 0, cellsY: 0 };
const standing: Standing = {
  facing: 90,
  randomFacing: false,
  scaling: "all",
  scale: 2,
  variation: null,
};
const middle = [0, 0] as const;

describe("the grid", () => {
  it("puts an even texture on its lines and an odd one between them, as the core does", () => {
    expect(snapped([70, 100], [4, 4], 0)).toEqual([64, 128]);
    expect(snapped([70, 100], [2, 2], 0)).toEqual([96, 96]);
    expect(snapped([-10, -70], [2, 2], 0)).toEqual([-32, -96]);
  });

  it("has it turned at 0 and 180 degrees", () => {
    expect(snapped([70, 100], [2, 4], 90)).toEqual([96, 128]);
    expect(snapped([70, 100], [2, 4], 180)).toEqual([64, 96]);
  });

  it("leaves a type without a texture where it is put", () => {
    expect(snapped([70.5, 100], [0, 0], 0)).toEqual([70.5, 100]);
  });
});

describe("how a new thing stands", () => {
  it("is the facing its type has, else the one set or one by chance", () => {
    expect(spotAt(tree, standing, middle).facing).toBe(270);
    expect(spotAt(rock, standing, middle).facing).toBe(90);
    const random = { ...standing, randomFacing: true };
    expect(spotAt(rock, random, middle, () => 0.5).facing).toBe(180);
  });

  it("is scaled by chance between its type's least and most, along the axes asked", () => {
    const scales = (scaling: Standing["scaling"], random = () => 0) => {
      const { scaleX, scaleY, scaleZ } = spotAt(rock, { ...standing, scaling }, middle, random);
      return [scaleX, scaleY, scaleZ];
    };
    expect(scales("all")).toEqual([0.8, 0.8, 0.8]);
    expect(scales("width")).toEqual([0.8, 0.8, 2]);
    expect(scales("height")).toEqual([2, 2, 0.8]);
    expect(scales("set")).toEqual([2, 2, 2]);
    expect(new Set(scales("each", seeded(3))).size).toBe(3);
  });

  it("has the variation set, or any of its type's", () => {
    expect(spotAt(rock, { ...standing, variation: 2 }, middle).variation).toBe(2);
    expect(spotAt(rock, { ...standing, variation: 9 }, middle).variation).toBe(4);
    expect(spotAt(rock, standing, middle, () => 0.99).variation).toBe(4);
  });

  it("is drawn as its type's sample, on the ground there", () => {
    const spot = spotAt(tree, { ...standing, scaling: "set", variation: 3 }, [64, 128]);
    expect(ghostOf(tree, spot, 100)).toMatchObject({
      variation: 3,
      x: 64,
      y: 128,
      z: 110,
      facing: Math.PI * 1.5,
      scaleX: 2,
      scaleZ: 4,
    });
    expect(ghostOf({ ...tree, samples: [] }, spot, 100)).toBeNull();
  });
});

describe("a brush of things", () => {
  it("is one at size 1, and a grid of them above", () => {
    const square = (size: number) =>
      spotsUnder(tree, standing, middle, { shape: "square", size }).map(({ x, y }) => `${x},${y}`);
    expect(square(1)).toHaveLength(1);
    expect(new Set(square(2)).size).toBe(9);
  });

  it("has the rows of a round one as World Editor's: every other one half a step off", () => {
    const round = (type: PlaceType, size: number) =>
      spotsUnder(type, standing, [320, 320], { shape: "circle", size });
    expect([2, 3, 5, 8].map((size) => round(tree, size).length)).toEqual([7, 15, 57, 183]);
    const rowOf = (type: PlaceType, size: number, up: number) =>
      round(type, size).flatMap(({ x, y }) => (y === 320 + up ? [x - 320] : []));
    expect(rowOf(tree, 3, 0)).toEqual([-256, -128, 0, 128, 256]);
    expect(rowOf(tree, 3, -128)).toEqual([-192, -64, 64, 192]);
    expect(rowOf(tree, 3, 256)).toEqual([0]);
    expect(rowOf(tree, 8, 128).at(0)).toBe(-960);
    expect(rowOf(tree, 8, 128).at(-1)).toBe(832);
  });

  it("puts them as close as their pathing goes, the longer way of it", () => {
    const xs = (type: PlaceType) => {
      const all = spotsUnder(type, standing, middle, { shape: "square", size: 2 }).map(
        ({ x }) => x,
      );
      return [...new Set(all)].sort((a, b) => a - b);
    };
    expect(xs({ ...tree, cellsX: 20, cellsY: 4 })).toEqual([-640, 0, 640]);
    expect(xs({ ...tree, cellsX: 2, cellsY: 2 })).toEqual([-32, 32, 96]);
  });

  it("is one of a type without pathing, where the mouse is", () => {
    const spots = spotsUnder(rock, standing, [70.5, 100], { shape: "square", size: 8 });
    expect(spots.map(({ x, y }) => [x, y])).toEqual([[70.5, 100]]);
  });

  it("comes out the same from the same seed", () => {
    const once = () => spotsUnder(tree, standing, middle, { shape: "circle", size: 3 }, seeded(7));
    expect(once()).toEqual(once());
  });

  it("leaves out what would stand on what is there", () => {
    const first = spotAt(tree, standing, middle);
    expect(crowded(tree, [first], { ...first, x: first.x + 64 })).toBe(true);
    expect(crowded(tree, [first], { ...first, x: first.x + 128 })).toBe(false);
  });
});
