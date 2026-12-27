import { describe, expect, it } from "vitest";
import type { PlacedThing, PlaceType, TypeLimits } from "../bridge/index.ts";
import { footman, limitsOf } from "../mapView/testing.ts";
import type { Land } from "./limits.ts";
import { crowded, ghostOf, type Standing, seeded, spotAt, spotsUnder } from "./placing.ts";

/** A type with these limits, as the core gives it: each of its samples has them. */
const typeOf = (limits: Partial<TypeLimits>, look: Partial<PlacedThing> = {}): PlaceType => ({
  name: "Rock",
  leastScale: 0.8,
  mostScale: 1.2,
  fixedFacing: -1,
  cellsX: limits.cellsX ?? 0,
  cellsY: limits.cellsY ?? 0,
  samples: Array.from({ length: 5 }, (_, variation) =>
    footman({ kind: "doodad", variation, z: 10, limits: limitsOf(limits), ...look }),
  ),
});
const south = { facing: 1.5 * Math.PI } as const;
const treeOf = (cellsX: number, cellsY: number): PlaceType => ({
  ...typeOf({ cellsX, cellsY, turns: "never" }, south),
  fixedFacing: 270,
});
const tree = treeOf(4, 4);
const rock = typeOf({});
/** Level ground at a height. */
const levelAt = (height: number): Land => ({
  groundAt: () => height,
  waterAt: () => null,
  onlyShipsAt: () => false,
});
const standing: Standing = {
  facing: 90,
  randomFacing: false,
  scaling: "all",
  scale: 2,
  variation: null,
};
const middle = [0, 0] as const;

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
    expect(ghostOf(tree, spot, levelAt(100))).toMatchObject({
      variation: 3,
      x: 64,
      y: 128,
      z: 110,
      facing: Math.PI * 1.5,
      scaleX: 2,
      scaleZ: 2,
    });
    expect(ghostOf({ ...tree, samples: [] }, spot, levelAt(100))).toBeNull();
  });
});

describe("what is shown before it is placed", () => {
  const shown = (type: PlaceType, how: Partial<Standing> = {}, land = levelAt(0)) =>
    ghostOf(type, spotAt(type, { ...standing, ...how }, middle), land);

  it("is as large as the core draws it, within what its type allows", () => {
    const scales = (least: number, most: number, own = 1) =>
      typeOf({ scales: { least, most, own, classic: own } }, { scaleX: Math.max(least, 1) * own });
    const set = { scaling: "set", scale: 3 } as const;
    // A fence that has one size, a lily pad, one drawn at half its size, and a tree, whose scale is its file's.
    const fence = { ...scales(1.2, 1.2), leastScale: 1.2, mostScale: 1.2 };
    expect(shown(fence)?.scaleX).toBeCloseTo(1.2);
    expect(shown(scales(0.8, 1.2), set)?.scaleX).toBeCloseTo(1.2);
    expect(shown(scales(0.8, 4, 0.5), set)?.scaleX).toBeCloseTo(1.5);
    expect(shown(tree, { ...set, scale: 20 })?.scaleX).toBe(10);
  });

  it("has the scale of its type when it is no doodad", () => {
    const set = { scaling: "set", scale: 3 } as const;
    const unit = typeOf({}, { kind: "unit", scaleX: 1.3 });
    expect(spotAt(unit, { ...standing, ...set }, middle)).toMatchObject({ scaleX: 1, scaleZ: 1 });
    expect(shown(unit, set)?.scaleX).toBe(1.3);
  });

  it("faces the quarter that it will", () => {
    const gate = typeOf({ cellsX: 4, cellsY: 12, turns: "quarters" });
    const facing = (asked: number) => (shown(gate, { facing: asked })?.facing ?? 0) / Math.PI;
    expect([facing(100), facing(300), facing(330)]).toEqual([0.5, 1.5, 0]);
  });

  it("is a building on the grid by its cells as they lie, however it faces", () => {
    const house = typeOf({ cellsX: 6, cellsY: 4 }, { kind: "unit" });
    const at = (facing: number) => {
      const { x, y } = spotAt(house, { ...standing, facing }, [100, 90]);
      return [x, y];
    };
    expect([at(0), at(90)]).toEqual([
      [96, 64],
      [96, 64],
    ]);
  });

  it("floats, and leans with the slope, as it will", () => {
    const sea = { ...levelAt(-200), waterAt: () => 0 };
    expect(shown(typeOf({ floats: "always" }, { kind: "unit" }), {}, sea)?.z).toBe(10);
    const footing = { reach: 20, highest: false, mostPitch: 1, mostRoll: 1 };
    const slope = { ...levelAt(0), groundAt: (x: number) => x / 2 };
    const engine = shown(typeOf({ footing }, { kind: "unit" }), { facing: 0 }, slope);
    expect(engine?.pitch).toBeCloseTo(-Math.atan(0.5));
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
    expect(xs(treeOf(20, 4))).toEqual([-640, 0, 640]);
    expect(xs(treeOf(2, 2))).toEqual([-32, 32, 96]);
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
