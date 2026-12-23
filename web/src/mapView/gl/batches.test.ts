import { mat4, vec3 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { type PlacedThing, playerRules, type Scene } from "../../bridge/index.ts";
import type { ShorePiece } from "../shore.ts";
import { footman } from "../testing.ts";
import {
  byModel,
  cliffBatches,
  instanceFloats,
  instanceMatrix,
  linkedBatch,
  markerColor,
  shoreBatches,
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

  it("gives markers their own colour by kind", () => {
    expect(markerColor("startLocation")).not.toEqual(markerColor("unit"));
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
    expect(linked).toMatchObject({ model: "Gate\\GateDeath.mdl", count: 2, numbers: [7, 8] });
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

describe("byModel", () => {
  it("groups by model, texture and pose, and leaves markers out", () => {
    const groups = byModel([
      footman({ number: 1 }),
      footman({ number: 2 }),
      footman({ number: 3, model: "Doodads\\Tree.mdl", texture: "Ashen.blp" }),
      footman({ number: 4, model: "Doodads\\Tree.mdl", texture: "Summer.blp" }),
      footman({ number: 5, model: null }),
      footman({ number: 6 }),
      footman({ number: 7, dead: true }),
    ]);
    expect([...groups.values()].map((group) => group.map((each) => each.number))).toEqual([
      [1, 2, 6],
      [3],
      [4],
      [7],
    ]);
  });
});
