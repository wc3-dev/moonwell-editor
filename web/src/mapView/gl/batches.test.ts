import { mat4, vec3 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import {
  type CliffPiece,
  type PlacedThing,
  playerRules,
  type Scene,
  thingRules,
} from "../../bridge/index.ts";
import type { ShorePiece } from "../shore.ts";
import { footman } from "../testing.ts";
import {
  type Batch,
  byModel,
  classicBatch,
  cliffBatches,
  helperOf,
  instanceFloats,
  instanceMatrix,
  linkedBatch,
  shoreBatches,
  singleBatch,
  thingBatches,
} from "./batches.ts";
import { rgb } from "./color.ts";

const scene = {
  left: -1024,
  bottom: -512,
  cliffTextures: ["TerrainArt\\Icecrown\\Ice_Cliff0.blp", "TerrainArt\\Icecrown\\Ice_Cliff1.blp"],
  cliffs: [
    {
      column: 2,
      row: 3,
      across: 1,
      up: 1,
      model: "Doodads\\Terrain\\Cliffs\\CliffsBAAA0.mdx",
      cliffType: 1,
      baseZ: 128,
    },
    {
      column: 4,
      row: 3,
      across: 1,
      up: 2,
      model: "Doodads\\Terrain\\Cliffs\\CliffsBAAA0.mdx",
      cliffType: 1,
      baseZ: 0,
    },
  ],
} as unknown as Scene;

function at(floats: Float32Array, instance: number, point: [number, number, number]): vec3 {
  const m = floats.subarray(instance * instanceFloats, instance * instanceFloats + 16);
  return vec3.transformMat4(vec3.create(), point, m);
}

describe("cliffBatches", () => {
  it("puts each cliff model at its tile's corner and level, turned a quarter clockwise, in its type's texture", () => {
    const [batch] = cliffBatches(scene);
    expect(batch).toMatchObject({
      model: scene.cliffs[0]?.model,
      texture: scene.cliffTextures[1],
      cliff: true,
    });
    expect(batch?.count).toBe(2);
    const origin = at(batch?.instances ?? new Float32Array(), 0, [0, 0, 0]);
    expect(Array.from(origin)).toEqual([-1024 + 256, -512 + 384, 128]);
    // Each has its place among the copies.
    const floats = batch?.instances ?? new Float32Array();
    expect([floats[22], floats[instanceFloats + 22]]).toEqual([0, 1]);
    // The corner of the four by four tiles it takes its shade from; the second lies over two such blocks.
    expect([floats[19], floats[20]]).toEqual([-1024, -512]);
    expect([floats[instanceFloats + 19], floats[instanceFloats + 20]]).toEqual([-512, 0]);
    // The model's x runs south, as HiveWE turns cliff models.
    const east = at(batch?.instances ?? new Float32Array(), 0, [1, 0, 0]);
    expect(east[0]).toBeCloseTo(-768, 5);
    expect(east[1]).toBeCloseTo(-129, 5);
  });
});

it("draws the cliffs of all types that have one texture", () => {
  const cliff = (column: number, cliffType: number): CliffPiece => ({
    ...{ column, row: 0, model: "CliffsAABB0.mdx", cliffType, baseZ: 0 },
    ...{ across: 1, up: 1 },
  });
  const cliffs = [cliff(1, 0), cliff(2, 0), cliff(5, 1), cliff(7, 2)];
  // The core has no texture for a type that the game's table does not list.
  const batches = cliffBatches({ left: 0, bottom: 0, cliffs, cliffTextures: ["", "", "Dirt.blp"] });
  expect(new Set(batches.map(({ key }) => key)).size).toBe(batches.length);
  expect(batches.map(({ pieces }) => pieces.map((piece) => piece?.column))).toEqual([
    [1, 2, 5],
    [7],
  ]);
});

describe("batches after an edit", () => {
  const [first, second] = scene.cliffs;
  if (!first || !second) throw new Error("no cliffs");

  /** Where along x each of a cliff batch's copies stands, in tiles; null for a hole. */
  const columns = (batch: Batch | undefined) =>
    batch?.pieces.map((piece, copy) => {
      const x = batch.instances[copy * instanceFloats + 12] ?? 0;
      return piece && (x - scene.left) / 128;
    });

  it("are the old ones of cliffs that all stay, and have a cliff's texture by its path", () => {
    const old = cliffBatches({
      ...scene,
      cliffs: [first, { ...second, model: "Doodads\\Terrain\\Cliffs\\CliffsAAAB0.mdx" }],
    });
    // One of the models stands elsewhere.
    const cliffs = [first, { ...second, column: 9, model: old[1]?.model ?? "" }];
    const now = cliffBatches({ ...scene, cliffs }, old);
    expect(now[0]).toBe(old[0]);
    expect(now[1]).not.toBe(old[1]);
    expect(columns(now[1])).toEqual([9]);
    // Another type comes before its own in the map's list.
    const [again] = cliffBatches({
      ...scene,
      cliffTextures: ["TerrainArt\\Dirt.blp", ...scene.cliffTextures],
      cliffs: [{ ...first, cliffType: 2 }],
    });
    expect(again?.key).toBe(old[0]?.key);
  });

  it("keep each cliff at its place, and put a new one where one has gone", () => {
    const at = (column: number) => ({ ...first, column });
    const [one, two, three, four] = [at(1), at(2), at(3), at(4)];
    const edit = (cliffs: CliffPiece[], old: Batch[]) => cliffBatches({ ...scene, cliffs }, old);
    const all = edit([one, two, three], []);
    const fewer = edit([two, three], all);
    expect(columns(fewer[0])).toEqual([null, 2, 3]);
    // No view sees a hole.
    expect(fewer[0]?.instances.subarray(0, instanceFloats).every(Number.isNaN)).toBe(true);
    expect(edit([two, three], fewer)[0]).toBe(fewer[0]);
    const more = edit([two, three, four, one], fewer);
    expect(columns(more[0])?.toSorted()).toEqual([1, 2, 3, 4]);
    expect(columns(more[0])?.slice(1, 3)).toEqual([2, 3]);
    expect(more[0]?.instances[3 * instanceFloats + 22]).toBe(3);
  });

  it("are the old ones of things that are all the same", () => {
    const trees = [1, 2].map((number) => footman({ number, model: "Tree.mdl" }));
    const men = [3, 4].map((number) => footman({ number }));
    const old = thingBatches([...trees, ...men]);
    const [tree] = trees;
    const now = thingBatches(
      [...men, footman({ number: 1, model: "Tree.mdl", x: 9 }), ...trees.slice(1)],
      old,
    );
    expect(now[0]).toBe(old[1]);
    expect(now[1]).not.toBe(old[0]);
    expect(now[1]?.key).toBe(old[0]?.key);
    const x = (copy: number) => now[1]?.instances[copy * instanceFloats + 12];
    expect([x(0), x(1)]).toEqual([9, 0]);
    expect(tree && thingBatches([tree], old)[0]).not.toBe(old[0]);
  });
});

describe("shoreBatches", () => {
  const shore = { straight: "Shoreline0.mdx", inside: "Inside0.mdx", outside: "Outside0.mdx" };
  const pieces: ShorePiece[] = [
    { kind: "straight", x: 64, y: -192, z: 30, turns: 1 },
    { kind: "outside", x: 192, y: -192, z: 20, turns: 0 },
    { kind: "straight", x: 320, y: -192, z: 10, turns: 2 },
  ];

  it("stands each piece where its shore runs, turned to the left by its quarters", () => {
    const [straight, outside, ...more] = shoreBatches(shore, pieces);
    expect(more).toEqual([]);
    expect(straight).toMatchObject({ model: shore.straight, count: 2, cliff: false, kind: null });
    expect(outside).toMatchObject({ model: shore.outside, count: 1 });
    const floats = straight?.instances ?? new Float32Array();
    const east = at(floats, 0, [50, 0, 5]);
    expect(east[0]).toBeCloseTo(64);
    expect(east[1]).toBeCloseTo(-142);
    expect(east[2]).toBeCloseTo(35);
    expect(at(floats, 1, [50, 0, 5])[0]).toBeCloseTo(270);
  });

  it("numbers a piece by its tile, so that its particles keep their places whatever others there are", () => {
    const number = (list: ShorePiece[], copy: number) =>
      shoreBatches(shore, list)[0]?.instances[copy * instanceFloats + 22];
    expect(number(pieces, 1)).toBe(number(pieces.slice(2), 0));
    expect(number(pieces, 1)).not.toBe(number(pieces, 0));
    expect(number(pieces, 0)).toBeGreaterThanOrEqual(0);
  });

  it("puts the pieces together that have one model (Outland's)", () => {
    const one = { straight: "Abyss0.mdx", inside: "Abyss0.mdx", outside: "Abyss0.mdx" };
    expect(shoreBatches(one, pieces).map(({ count }) => count)).toEqual([3]);
  });

  it("is nothing where the water has no such models", () => {
    expect(shoreBatches(null, pieces)).toEqual([]);
  });
});

describe("thingBatches", () => {
  it("keeps what is hidden by itself, so that it is still there for the map's picture", () => {
    const men = [footman(), footman({ number: 2 }), footman({ number: 3 })];
    const batches = thingBatches(men, [], new Set([2]));
    expect(
      batches.map(({ things, hidden }) => [things.map(({ number }) => number), hidden]),
    ).toEqual([
      [[1, 3], false],
      [[2], true],
    ]);
  });

  const thing = (change: Partial<PlacedThing>) =>
    footman({ number: 7, x: 10, y: 20, z: 30, player: 1, tint: 0xff8000, ...change });

  it("gives each copy its tint, team colour and number", () => {
    const [batch] = thingBatches([thing({})]);
    const floats = batch?.instances ?? new Float32Array();
    expect(Array.from(floats.subarray(16, 19))).toEqual(
      [1, 128 / 255, 0].map((v) => Math.fround(v)),
    );
    expect(floats[19]).toBeCloseTo(0, 3); // player 2 is blue: no red
    expect(floats[22]).toBe(7);
  });

  it("gives a neutral hostile creep the neutral players' grey, not player 1's red", () => {
    const [batch] = thingBatches([thing({ player: 24 })]);
    expect(Array.from(batch?.instances.subarray(19, 22) ?? [])).toEqual(
      rgb(playerRules.neutralColor).map((v) => Math.fround(v)),
    );
  });

  it("has World Editor's box where a thing is that shows nothing, the same one until that is another", () => {
    const tree = thing({ kind: "destructable", texture: "Ashen.blp", dead: true, scaleX: 2 });
    const [batch] = thingBatches([helperOf(tree)]);
    expect(batch).toMatchObject({ kind: "destructable", texture: null, pose: [], count: 1 });
    expect(batch?.model).toBe(thingRules.unknownModel);
    expect(batch?.things[0]).toMatchObject({ number: 7, x: 10, y: 20, scaleX: 2, tint: 0xffffff });
    expect(thingBatches([helperOf(tree)], batch ? [batch] : [])[0]).toBe(batch);
    expect(helperOf({ ...tree })).not.toBe(helperOf(tree));
  });
});

describe("instanceMatrix", () => {
  it("puts a model at its place, turned to its facing and scaled", () => {
    const matrix = instanceMatrix(
      footman({ x: 100, y: 200, z: 30, facing: Math.PI / 2, scaleX: 2, scaleY: 2, scaleZ: 2 }),
    );
    const ahead = vec3.transformMat4(vec3.create(), [1, 0, 0], matrix);
    expect(ahead[0]).toBeCloseTo(100, 5);
    expect(ahead[1]).toBeCloseTo(202, 5);
    expect(ahead[2]).toBeCloseTo(30, 5);
  });

  // Measured in 3.0.1 on bridges and rocks with a roll and a pitch of their own, and on units on a slope.
  it("turns it to its facing last, after its pitch and, before that, its roll", () => {
    const at = (change: Partial<PlacedThing>, point: [number, number, number]) =>
      Array.from(vec3.transformMat4(vec3.create(), point, instanceMatrix(footman(change))));
    const quarter = Math.PI / 2;
    // A pitch puts its nose down, a roll its left side up.
    expect(at({ pitch: quarter }, [1, 0, 0])[2]).toBeCloseTo(-1, 5);
    expect(at({ roll: quarter }, [0, 1, 0])[2]).toBeCloseTo(1, 5);
    const all = at({ facing: quarter, pitch: quarter, roll: quarter }, [0, 1, 0]);
    // Its left goes up by the roll, forward by the pitch and north by the facing.
    [0, 1, 0].forEach((part, axis) => {
      expect(all[axis]).toBeCloseTo(part, 5);
    });
  });
});

describe("linkedBatch", () => {
  it("puts another model on each copy, where the first says, with the copy's own colours and number", () => {
    const things = [footman({ x: 100, number: 7 }), footman({ x: 300, scaleX: 2, number: 8 })];
    const [batch] = thingBatches(things);
    if (!batch) throw new Error("no batch");
    const linked = linkedBatch(batch, {
      path: "Gate\\GateDeath.mdl",
      matrix: mat4.fromTranslation(mat4.create(), [10, 0, 5]),
    });
    expect(linked).toMatchObject({ model: "Gate\\GateDeath.mdl", count: 2, things });
    expect(linked.key).not.toBe(batch.key);
    expect(linked.pose).toEqual([]);
    expect(Array.from(at(linked.instances, 0, [0, 0, 0]))).toEqual([110, 0, 5]);
    expect(Array.from(at(linked.instances, 1, [0, 0, 0]))).toEqual([320, 0, 5]);
    expect(linked.instances[instanceFloats + 22]).toBe(8);
    expect(Array.from(at(batch.instances, 0, [0, 0, 0]))).toEqual([100, 0, 0]);
  });
});

describe("what a dead thing brings along", () => {
  it("keeps still as it starts", () => {
    const [gate] = thingBatches([footman({ dead: true })]);
    if (!gate) throw new Error("no batch");
    expect(linkedBatch(gate, { path: "Doors.mdl", matrix: mat4.create() }).pose).toBe("still");
  });
});

describe("a model by itself", () => {
  it("stands in the middle in its team's colour, and what it brings along stands beside its animation", () => {
    const single = singleBatch("Footman.mdl", "Own.blp", 3, [0, 0.5, 1]);
    expect(single).toMatchObject({ model: "Footman.mdl", texture: "Own.blp", pose: 3, count: 1 });
    expect(Array.from(at(single.instances, 0, [1, 2, 3]))).toEqual([1, 2, 3]);
    expect(Array.from(single.instances.subarray(16))).toEqual([1, 1, 1, 0, 0.5, 1, 0]);
    expect(linkedBatch(single, { path: "Doors.mdl", matrix: mat4.create() }).pose).toEqual([]);
  });
});

describe("classicBatch", () => {
  it("has the animation with the same name, as its number is the other file's", () => {
    const picked = singleBatch("Rune.mdl", null, 2, [1, 0, 0], "Birth");
    expect(classicBatch(picked)).toMatchObject({ classic: true, pose: { name: "Birth" } });
    expect(classicBatch(singleBatch("Rune.mdl", null, 2, [1, 0, 0])).pose).toEqual([]);
    const [dead] = thingBatches([footman({ dead: true })]);
    expect(dead && classicBatch(dead).pose).toBe("death");
    // What it brings along stands beside it.
    const link = { path: "Doors.mdl", matrix: mat4.create() };
    expect(linkedBatch(classicBatch(picked), link).pose).toEqual([]);
  });
});

describe("byModel", () => {
  it("groups by kind, model, texture and pose", () => {
    const groups = byModel([
      footman({ number: 1 }),
      footman({ number: 2 }),
      footman({ number: 3, model: "Doodads\\Tree.mdl", texture: "Ashen.blp" }),
      footman({ number: 4, model: "Doodads\\Tree.mdl", texture: "Summer.blp" }),
      footman({ number: 6 }),
      footman({ number: 7, dead: true }),
      footman({ number: 8, kind: "doodad" }),
    ]);
    expect([...groups.values()].map((group) => group.map((each) => each.number))).toEqual([
      [1, 2, 6],
      [3],
      [4],
      [7],
      [8],
    ]);
  });
});
