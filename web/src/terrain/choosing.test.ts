import { describe, expect, it } from "vitest";
import type { PlacedThing, ThingKind } from "../bridge/index.ts";
import { regionMark } from "../mapView/testing.ts";
import {
  areaOf,
  areaOutline,
  boxOf,
  regionsInBox,
  thingsInBox,
  thingsOn,
  toggled,
} from "./choosing.ts";

const thing = (number: number, x: number, y: number, kind: ThingKind = "unit") =>
  ({ number, kind, x, y, z: 0 }) as PlacedThing;

describe("a box on the view", () => {
  const things = [thing(1, 0, 0), thing(2, 400, 0), thing(3, 10, 10, "doodad"), thing(4, -999, 0)];
  // Straight down on 0, 0 in the middle of 800 by 800; what is far to the left is behind the camera.
  const onView = (x: number, y: number): [number, number] | null =>
    x < -900 ? null : [400 + x, 400 - y];
  const find = (...kinds: ThingKind[]) =>
    thingsInBox(things, boxOf([450, 450], [350, 350]), ({ kind }) => kinds.includes(kind), onView);

  it("has the things whose feet are in it, whichever way it was drawn", () => {
    expect(find("unit", "doodad")).toEqual([1, 3]);
  });

  it("leaves out the kinds that do not show", () => {
    expect(find("unit")).toEqual([1]);
  });
});

describe("a box round regions", () => {
  const large = regionMark({ left: -300, bottom: -300, right: 300, top: 300 });
  const small = regionMark({ number: 2, left: 0, bottom: 0, right: 64, top: 64 });
  const find = (from: [number, number], to: [number, number]) =>
    regionsInBox([large, small], boxOf(from, to), (x, y) => (x < -900 ? null : [x, y]));

  it("has those whose edges it touches or holds, and not one that it lies in", () => {
    expect(find([-20, -20], [100, 100])).toEqual([2]);
    expect(find([30, 30], [34, 34])).toEqual([]);
    expect(find([-400, -400], [400, 400])).toEqual([1, 2]);
    // Thinner than the pieces the edge is looked at in.
    expect(find([-303, 41], [-297, 43])).toEqual([1]);
    expect(find([400, 400], [500, 500])).toEqual([]);
  });

  it("leaves out what is behind the camera", () => {
    const behind = regionMark({ left: -1000, bottom: 0, right: -950, top: 50 });
    expect(regionsInBox([behind], boxOf([-2000, -2000], [0, 2000]), () => null)).toEqual([]);
  });
});

describe("a piece of the ground", () => {
  const corners = { left: -256, bottom: -256, columns: 5, rows: 5 };

  it("is the corners nearest a drag's ends, kept to the map", () => {
    expect(areaOf(corners, [130, 10], [-130, -900])).toEqual({
      left: 1,
      bottom: 0,
      right: 3,
      top: 2,
    });
  });

  it("has the things that stand on it", () => {
    const area = { left: 1, bottom: 1, right: 2, top: 2 };
    expect(areaOutline(corners, area)[0]).toEqual([-192, -192]);
    const things = [thing(1, -190, 0), thing(2, 65, 0), thing(3, 0, 0)];
    expect(thingsOn(things, corners, area)).toEqual([1, 3]);
  });
});

describe("what is chosen", () => {
  it("is added to, or taken out of when all of it is in", () => {
    expect(toggled([1, 2], [2, 3])).toEqual([1, 2, 3]);
    expect(toggled([1, 2, 3], [2, 3])).toEqual([1]);
  });
});
