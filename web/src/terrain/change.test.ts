import { describe, expect, it, vi } from "vitest";
import type { PlacedThing } from "../bridge/index.ts";
import { footman } from "../mapView/testing.ts";
import { type Change, ghostsOf, make, middleAfter } from "./change.ts";
import type { Kit } from "./kit.ts";

/** A map of 2048 by 2048 around 0, 0 with these things chosen. */
function kitOf(...places: [x: number, y: number][]) {
  const things = places.map(([x, y], at): PlacedThing => footman({ number: at + 1, x, y }));
  const edit = vi.fn(async () => true);
  const view = {
    edges: { left: -1024, bottom: -1024, right: 1024, top: 1024 },
    groundAt: () => 0,
  };
  const kit = { chosen: { things, numbers: things.map(({ number }) => number) }, view, edit };
  return kit as unknown as Kit & typeof kit;
}

const placesAfter = (kit: Kit, change: Change) =>
  ghostsOf(kit, change).map(({ x, y }) => [Math.round(x) + 0, Math.round(y) + 0]);
const quarter = Math.PI / 2;

describe("things that are moved", () => {
  it("go no further than the outermost of them can, and keep their places to each other", () => {
    const kit = kitOf([0, 0], [900, 100]);
    const change = { by: [300, -50], turn: 0 } as const;
    expect(placesAfter(kit, change)).toEqual([
      [124, -50],
      [1024, 50],
    ]);
    expect(middleAfter(kit, change)).toEqual([450 + 124, 50 - 50]);
  });

  it("go by whole steps when they go in steps", async () => {
    const kit = kitOf([900, -1000]);
    const by = (x: number, y: number): Change => ({ by: [x, y], turn: 0, step: 64 });
    expect(placesAfter(kit, by(128, 0))).toEqual([[964, -1000]]);
    expect(placesAfter(kit, by(64, -64))).toEqual([[964, -1000]]);
    await make(kit, by(0, -64));
    expect(kit.edit).not.toHaveBeenCalled();
    await make(kit, by(0, 64));
    expect(kit.edit).toHaveBeenCalledOnce();
  });

  it("go no further off the map when they are off it, but may come back a little", () => {
    const kit = kitOf([1300, 0], [900, 0]);
    const to = (x: number) => placesAfter(kit, { by: [x, 10], turn: 0 }).map(([at]) => at);
    expect(to(64)).toEqual([1300, 900]);
    expect(to(-64)).toEqual([1236, 836]);
  });
});

describe("things that are turned together", () => {
  it("all move back alike where some would be off the map", () => {
    const kit = kitOf([1000, -300], [1000, 300]);
    const change = { by: [0, 0], turn: quarter } as const;
    expect(placesAfter(kit, change)).toEqual([
      [1024, 0],
      [424, 0],
    ]);
    expect(middleAfter(kit, change)).toEqual([expect.closeTo(724), expect.closeTo(0)]);
  });

  it("stay about their middle where there is room", () => {
    const kit = kitOf([0, -300], [0, 300]);
    expect(placesAfter(kit, { by: [0, 0], turn: -quarter })).toEqual([
      [-300, 0],
      [300, 0],
    ]);
  });
});
