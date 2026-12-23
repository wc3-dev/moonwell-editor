import { describe, expect, it } from "vitest";
import type { CameraMark, PlacedThing, RegionMark } from "../bridge/index.ts";
import type { Under } from "../mapView/index.ts";
import { picked } from "./picked.ts";

const nothing: Under = { thing: null, camera: null, region: null, ground: null };
const thing = (change: Partial<PlacedThing> = {}) =>
  ({
    kind: "unit",
    typeId: "hfoo",
    name: "Footman",
    ref: "gg_unit_hfoo_0001",
    x: 10,
    y: 20,
    owner: 0,
    ...change,
  }) as PlacedThing;
const camera = { name: "Intro", ref: "gg_cam_Intro", x: 5, y: 6 } as CameraMark;
const region = {
  name: "Spawn",
  ref: "gg_rct_Spawn",
  left: 0,
  bottom: 0,
  right: 100,
  top: 40,
} as RegionMark;

describe("what is meant at a point", () => {
  it("is a thing, else a camera, a region, or the ground", () => {
    const all: Under = { thing: thing(), camera, region, ground: [1.4, 2.6, -3.2] };
    expect(picked(all)).toMatchObject({
      text: "Footman · hfoo · gg_unit_hfoo_0001",
      owner: "Player 1",
      x: 10,
      y: 20,
      mark: null,
    });
    expect(picked({ ...all, thing: null })).toMatchObject({
      text: "Intro · gg_cam_Intro",
      mark: "gg_cam_Intro",
    });
    expect(picked({ ...all, thing: null, camera: null })).toMatchObject({
      text: "Spawn · gg_rct_Spawn",
      x: 50,
      y: 20,
      mark: "gg_rct_Spawn",
    });
    expect(picked({ ...nothing, ground: all.ground })?.text).toBe("Point 1, 3, -3");
    expect(picked(nothing)).toBeNull();
  });

  it("has an owner only for a unit and a start location", () => {
    const owner = (change: Partial<PlacedThing>) =>
      picked({ ...nothing, thing: thing(change) })?.owner;
    expect(owner({ kind: "startLocation", owner: 11 })).toBe("Player 12");
    expect(owner({ owner: 24 })).toBe("Neutral Hostile");
    expect(owner({ owner: 27 })).toBe("Neutral Passive");
    expect(owner({ kind: "item", owner: 27 })).toBe("");
    expect(owner({ kind: "doodad", owner: -1 })).toBe("");
  });
});
