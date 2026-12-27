import { describe, expect, it, vi } from "vitest";
import type { PlacedThing } from "../bridge/index.ts";
import { footman } from "../mapView/testing.ts";
import { type Change, fits, ghostsOf, make, middleAfter, tilted } from "./change.ts";
import type { Kit } from "./kit.ts";
import { Room } from "./room.ts";

/** A map of 2048 by 2048 around 0, 0 with these things chosen. */
function kitOf(...places: [x: number, y: number][]) {
  const things = places.map(([x, y], at): PlacedThing => footman({ number: at + 1, x, y }));
  const edit = vi.fn(async () => true);
  const view = {
    edges: { left: -1024, bottom: -1024, right: 1024, top: 1024 },
    groundAt: () => 0,
  };
  const chosen = { things, numbers: things.map(({ number }) => number) };
  const kit = { chosen, view, edit, tools: { overlap: false, overlaps: {} } };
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

describe("things with a pathing texture", () => {
  const body = { radius: 0, air: false, across: 4, up: 4, cells: "2".repeat(16) };
  const tree = footman({ number: 1, kind: "destructable", body });
  /** The tree chosen, and another east of it. */
  const kit = {
    ...kitOf([0, 0]),
    chosen: { things: [tree], numbers: [1], doodads: [1] },
    room: new Room([tree, footman({ number: 2, x: 256, body })]),
  } as unknown as Kit;
  const by = (x: number): Change => ({ by: [x, 0], turn: 0 });

  it("go by the lines of the grid, as the core puts them there", () => {
    expect(placesAfter(kit, by(40))).toEqual([[64, 0]]);
    expect(placesAfter(kit, by(20))).toEqual([[0, 0]]);
  });

  it("go where there is room, or into others when they may", () => {
    expect([fits(kit, by(128)), fits(kit, by(192)), fits(kit, by(384))]).toEqual([
      true,
      false,
      true,
    ]);
    expect(fits({ ...kit, tools: { overlap: true } as Kit["tools"] }, by(192))).toBe(true);
  });

  it("have room for a copy beside them, but not in them", () => {
    const copy = (x: number) => fits(kit, { ...by(x), copies: true });
    expect([copy(64), copy(128), copy(192), copy(-128)]).toEqual([false, true, false, true]);
  });
});

describe("a thing that is tilted", () => {
  const angles = ({ facing, pitch, roll }: PlacedThing) =>
    [facing, pitch, roll].map((each) => Math.round(each * 1000) / 1000 + 0);

  it("leans about the axis of the map, whichever way it faces, as the core has it", () => {
    expect(angles(tilted(footman(), "north", 0.5))).toEqual([0, 0.5, 0]);
    expect(angles(tilted(footman(), "east", 0.5))).toEqual([0, 0, 0.5]);
    const north = footman({ facing: quarter });
    expect(angles(tilted(north, "east", 0.5))).toEqual([1.571, -0.5, 0]);
    expect(angles(tilted(north, "north", 0.5))).toEqual([1.571, 0, 0.5]);
  });

  it("is as it was once it is tilted back", () => {
    const leaning = footman({ facing: 0.7, pitch: 0.3, roll: -0.4 });
    const back = tilted(tilted(leaning, "east", 1.1), "east", -1.1);
    expect(angles(back)).toEqual([0.7, 0.3, -0.4]);
  });

  it("is a doodad or a destructable: units among them stay", async () => {
    const things = [footman(), footman({ number: 2, kind: "doodad" })];
    const kit = { ...kitOf([0, 0]), chosen: { things, numbers: [1, 2], doodads: [2] } };
    const change = { by: [0, 0], turn: 0.5, about: "north" } as const;
    expect(ghostsOf(kit as unknown as Kit, change).map(({ number }) => number)).toEqual([2]);
  });
});
