import { describe, expect, it } from "vitest";
import type { PlacedThing, Scene } from "../bridge/index.ts";
import type { Under } from "../mapView/index.ts";
import { cameraMark, footman, regionMark } from "../mapView/testing.ts";
import { describe as describeFound, describeThing, foundAt } from "./found.ts";

const nothing: Under = { thing: null, camera: null, region: null, ground: null };
const thing = footman({ x: 10, y: 20 });
const camera = cameraMark({ x: 5, y: 6 });
const region = regionMark({ right: 100, top: 40 });
const map = {
  scene: { cameras: [camera], regions: [region] } as unknown as Scene,
  things: new Map([[1, thing]]),
};

describe("what is meant at a point", () => {
  const said = (under: Under) => {
    const found = foundAt(under);
    return found && describeFound(found, map);
  };

  it("is a thing, else a camera, a region, or the ground", () => {
    const all: Under = { thing, camera, region, ground: [1.4, 2.6, -3.2] };
    expect(said(all)).toEqual({
      text: "Footman · hfoo · gg_unit_hfoo_0001",
      owner: "Player 1",
      x: 10,
      y: 20,
    });
    expect(said({ ...all, thing: null })).toMatchObject({ text: "Intro · gg_cam_Intro", x: 5 });
    expect(said({ ...all, thing: null, camera: null })).toMatchObject({
      text: "Spawn · gg_rct_Spawn",
      x: 50,
      y: 20,
    });
    expect(said({ ...nothing, ground: all.ground })?.text).toBe("Point 1, 3, -3");
    expect(said(nothing)).toBeNull();
  });

  it("is gone when the map has it no more", () => {
    const gone = { scene: { cameras: [], regions: [] } as unknown as Scene, things: new Map() };
    for (const under of [{ thing }, { camera }, { region }]) {
      const found = foundAt({ ...nothing, ...under });
      expect(found && describeFound(found, gone)).toBeNull();
    }
  });

  it("has an owner only for a unit and a start location", () => {
    const owner = (change: Partial<PlacedThing>) => describeThing(footman(change)).owner;
    expect(owner({ kind: "startLocation", owner: 11 })).toBe("Player 12");
    expect(owner({ owner: 24 })).toBe("Neutral Hostile");
    expect(owner({ owner: 27 })).toBe("Neutral Passive");
    expect(owner({ kind: "item", owner: 27 })).toBe("");
    expect(owner({ kind: "doodad", owner: -1 })).toBe("");
  });
});
