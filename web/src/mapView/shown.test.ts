import { describe, expect, it } from "vitest";
import {
  bytes,
  connect,
  part,
  pathingRules,
  type Scene,
  type TerrainChanges,
  thingsOf,
  toText,
} from "../bridge/index.ts";
import { editTheTerrain } from "../bridge/testing.ts";
import { allLayers } from "./layers.ts";
import { byNumber, onlyShipsAt, type Shown, takeOver } from "./shown.ts";
import { groundAt, readTerrain } from "./terrain.ts";
import { cameraMark, footman, regionMark, terrainBytes } from "./testing.ts";

const scene = {
  left: 0,
  bottom: 0,
  cliffs: [
    { column: 0, row: 0, model: "a" },
    { column: 1, row: 0, model: "b" },
    { column: 3, row: 2, model: "c" },
  ],
  regions: [regionMark()],
  cameras: [cameraMark()],
} as unknown as Scene;

const shownNow = (change: Partial<Shown> = {}): Shown => ({
  scene,
  terrain: readTerrain(
    terrainBytes(5, 5, () => 0),
    0,
    0,
  ),
  things: byNumber([1, 2, 3].map((number) => footman({ number }))),
  layers: allLayers,
  lights: null,
  pathing: null,
  hidden: new Set(),
  chosen: [],
  faint: false,
  marked: [],
  drafts: [],
  ghosts: [],
  outlines: [],
  ...change,
});

const nothing: TerrainChanges = {
  number: 1,
  scene: null,
  ground: null,
  cliffs: null,
  pathing: null,
  things: [],
  gone: [],
  regions: null,
  cameras: null,
};

describe("takeOver", () => {
  it("says of nothing that it changed", () => {
    const shown = shownNow();
    expect(takeOver(shown, nothing)).toEqual({
      ground: null,
      cliffs: false,
      things: false,
      marks: false,
      pathing: false,
    });
    expect(shown.scene).toEqual(scene);
  });

  it("puts the cliffs of an area in place of all there", () => {
    const shown = shownNow();
    const piece = { ...scene.cliffs[0], column: 1, row: 1, model: "d" } as Scene["cliffs"][number];
    const cliffs = { left: 1, bottom: 0, right: 2, top: 2, pieces: [piece] };
    expect(takeOver(shown, { ...nothing, cliffs }).cliffs).toBe(true);
    expect(shown.scene.cliffs.map(({ model }) => model)).toEqual(["a", "c", "d"]);
  });

  it("changes, adds and removes things by their numbers, and leaves the others as they are", () => {
    const shown = shownNow();
    const [first] = shown.things.values();
    const things = [footman({ number: 2, x: 9 }), footman({ number: 7 })];
    expect(takeOver(shown, { ...nothing, things, gone: [3] }).things).toBe(true);
    expect([...shown.things.keys()]).toEqual([1, 2, 7]);
    expect(shown.things.get(1)).toBe(first);
    expect(shown.things.get(2)?.x).toBe(9);
  });

  it("writes the pathing of an area into the map's, if that is there", () => {
    const pathing = { left: 1, bottom: 1, columns: 2, rows: 1, cells: toText([7, 8]) };
    const shown = shownNow();
    expect(takeOver(shown, { ...nothing, pathing }).pathing).toBe(false);
    shown.pathing = { columns: 3, rows: 2, cells: new Uint8Array(6) };
    expect(takeOver(shown, { ...nothing, pathing }).pathing).toBe(true);
    expect([...shown.pathing.cells]).toEqual([0, 0, 0, 0, 7, 8]);
  });

  it("follows the core through a conversation in which the ground is raised, a cliff made and undone", async () => {
    const core = editTheTerrain();
    connect(core);
    await part("map").open({ path: "C:\\Maps\\Sample", discard: false });
    const terrain = part("terrain");
    const whole = await terrain.scene({ mode: "de" });
    const ground = await bytes("terrain", "ground", { number: whole.ground });
    const shown = shownNow({
      scene: whole,
      terrain: readTerrain(ground, whole.left, whole.bottom),
      things: byNumber(thingsOf(await terrain.things({ mode: "de" }))),
    });
    const before = groundAt(shown.terrain, 0, 0);
    const pieces = shown.scene.cliffs.length;

    const brush = { shape: "circle", size: 2, strength: 5 } as const;
    const raise = (stroke: number) =>
      terrain.stroke({ stroke, tool: "raise", points: [{ x: 0, y: 0 }], brush });
    await raise(1);
    const raised = takeOver(shown, await terrain.changes({ since: 0, mode: "de" }));
    expect(groundAt(shown.terrain, 0, 0)).toBe(before + 64);
    expect(raised.ground).toMatchObject({
      area: { left: 6, bottom: 4, right: 10, top: 8 },
      tiles: false,
    });
    expect(raised.things).toBe(true);
    // Its middle raised again, what stands there with it.
    await raise(2);
    takeOver(shown, await terrain.changes({ since: 1, mode: "de" }));
    const there = [...shown.things.values()].filter(({ typeId, x, y }) => {
      return typeId === "hfoo" && Math.hypot(x, y) < 200;
    });
    expect(there.length).toBeGreaterThan(0);
    for (const { x, y, z } of there) expect(z).toBeCloseTo(groundAt(shown.terrain, x, y), 2);

    await terrain.stroke({ stroke: 3, tool: "cliffUp", points: [{ x: 256, y: 0 }], brush });
    const cliff = takeOver(shown, await terrain.changes({ since: 2, mode: "de" }));
    expect(cliff).toMatchObject({ ground: { tiles: true }, cliffs: true });
    expect(shown.scene.cliffs.length).toBeGreaterThan(pieces);
    await part("map").undo();
    takeOver(shown, await terrain.changes({ since: 3, mode: "de" }));
    expect(shown.scene.cliffs).toHaveLength(pieces);
    expect(core.unanswered).toEqual([]);
  });
});

it("knows where ships float and nothing walks, once the pathing is there", () => {
  const { notWalkable, notBuildable, notFloatable } = pathingRules;
  // Deep water, shallow water that is walked in, and a cliff.
  const cells = Uint8Array.of(notWalkable | notBuildable, notBuildable, notWalkable | notFloatable);
  const at = (x: number, pathing: Shown["pathing"]) => onlyShipsAt(shownNow({ pathing }), x, 10);
  const row = { columns: 3, rows: 1, cells };
  expect([at(10, row), at(40, row), at(80, row), at(200, row)]).toEqual([
    true,
    false,
    false,
    false,
  ]);
  expect(at(10, null)).toBe(false);
});
