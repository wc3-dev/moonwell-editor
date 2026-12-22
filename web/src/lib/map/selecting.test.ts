import { describe, expect, it } from "vitest";
import type { View } from "./camera.ts";
import { type PlacedThing, readTerrain, type ThingKind } from "./scene.ts";
import { areaOf, areaOutline, foundAgain, thingsInBox, thingsOn, toggled } from "./selecting.ts";
import { terrainBytes } from "./testTerrain.ts";

const thing = (number: number, x: number, y: number, more: Partial<PlacedThing> = {}) =>
  ({
    number,
    kind: "Unit",
    typeId: "hfoo",
    owner: 0,
    ref: null,
    x,
    y,
    z: 0,
    ...more,
  }) as PlacedThing;

describe("a box on the screen", () => {
  // Straight down on 0, 0.
  const view: View = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: Math.PI / 2 };
  const things = [thing(1, 0, 0), thing(2, 400, 0), thing(3, 10, 10, { kind: "Doodad" })];
  const find = (kinds: ThingKind[]) =>
    thingsInBox(things, view, 800, 800, { x0: 450, y0: 450, x1: 350, y1: 350 }, new Set(kinds));

  it("holds the things whose feet are in it, whichever way it was drawn", () => {
    expect(find(["Unit", "Doodad"])).toEqual([1, 3]);
  });

  it("leaves out the kinds not shown", () => {
    expect(find(["Unit"])).toEqual([1]);
  });
});

describe("a piece of the terrain", () => {
  const terrain = readTerrain(
    terrainBytes(5, 5, () => 0),
    -256,
    -256,
  );

  it("is the corners nearest a drag's ends, kept to the map", () => {
    expect(areaOf(terrain, [130, 10], [-130, -900])).toEqual({
      left: 1,
      bottom: 0,
      right: 3,
      top: 2,
    });
  });

  it("has the things that stand on it", () => {
    const area = { left: 1, bottom: 1, right: 2, top: 2 };
    expect(areaOutline(terrain, area)[0]).toEqual([-192, -192]);
    expect(thingsOn([thing(1, -190, 0), thing(2, 65, 0), thing(3, 0, 0)], terrain, area)).toEqual([
      1, 3,
    ]);
  });
});

describe("what was chosen", () => {
  it("is found again by its trigger name, or its type and place", () => {
    const was = [thing(4, 0, 0, { ref: "gg_unit_hfoo_0001" }), thing(5, 64, 0), thing(6, 128, 0)];
    const now = [thing(1, 64, 0), thing(2, 500, 500, { ref: "gg_unit_hfoo_0001" })];
    expect(foundAgain(was, now)).toEqual([2, 1]);
  });

  it("is found by its number when it moved without a name and nothing came or went", () => {
    const was = [thing(2, 0, 0, { kind: "Doodad" })];
    const now = [thing(1, 0, 0), thing(2, 64, 0, { kind: "Doodad" })];
    expect(foundAgain(was, now, 2)).toEqual([2]);
    expect(foundAgain(was, now, 3)).toEqual([]);
  });

  it("is added to, or taken out of when all of it is in", () => {
    expect(toggled([1, 2], [2, 3])).toEqual([1, 2, 3]);
    expect(toggled([1, 2, 3], [2, 3])).toEqual([1]);
  });
});
