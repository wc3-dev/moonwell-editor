import { describe, expect, it, vi } from "vitest";
import type { PlacedThing, TypeLimits } from "../bridge/index.ts";
import { footman } from "../mapView/testing.ts";
import { axesOf, type Change, fits, ghostsOf, make, middleAfter, tilted } from "./change.ts";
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
  const limits: TypeLimits = { cellsX: 4, cellsY: 4, turns: "never", scales: null };
  const tree = footman({ number: 1, kind: "destructable", body, limits });
  /** The tree chosen, and another east of it. */
  const kit = {
    ...kitOf([0, 0]),
    chosen: { things: [tree], numbers: [1], doodads: [1] },
    room: new Room([tree, footman({ number: 2, x: 256, body })]),
  } as unknown as Kit;
  const by = (x: number): Change => ({ by: [x, 0], turn: 0 });

  it("go by the lines of the grid, as the core puts them there", () => {
    expect(placesAfter(kit, by(40))).toEqual([[64, 0]]);
    // Not as far as to the next one: they stay.
    expect(placesAfter(kit, by(20))).toEqual([]);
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

describe("what a type keeps its things to", () => {
  const south = 1.5 * Math.PI;
  const limitsOf = (cellsX: number, cellsY: number, change: Partial<TypeLimits> = {}) => ({
    limits: { cellsX, cellsY, turns: "quarters", scales: null, ...change } satisfies TypeLimits,
  });
  /** With these things chosen, whatever stands beside them. */
  const kitWith = (...some: Partial<PlacedThing>[]) => {
    const things = some.map((each, at) =>
      footman({ number: at + 1, kind: "doodad", facing: south, ...each }),
    );
    const numbers = things.map(({ number }) => number);
    const chosen = { things, numbers, doodads: numbers };
    return { ...kitOf([0, 0]), chosen, room: new Room(things) } as unknown as Kit;
  };
  const turn = (kit: Kit, turn: number) => ghostsOf(kit, { by: [0, 0], turn });
  /** Turns them, one after the other, each from where the one before left them. */
  const turnedBy = (kit: Kit, ...turns: number[]) =>
    turns.reduce((now, by) => kitWith(...turn(now, by)), kit).chosen.things;
  const at = (things: readonly PlacedThing[]) => things.map(({ x, y }) => [x + 0, y + 0]);

  it("is a place on the grid, which four quarter turns bring one back to", () => {
    const granary = kitWith({ x: 0, y: 32, ...limitsOf(8, 6) });
    expect(at(turn(granary, quarter))).toEqual([[32, 64]]);
    expect(at(turnedBy(granary, quarter, -quarter))).toEqual([[0, 32]]);
    expect(at(turnedBy(granary, quarter, quarter, quarter, quarter))).toEqual([[0, 32]]);
  });

  it("is one that all go to alike, also those that stand anywhere", () => {
    const never = limitsOf(4, 4, { turns: "never" });
    const trees = kitWith({ x: 0, ...never }, { x: 192, ...never }, { x: 100, y: 10 });
    // The box is five squares wide and two high, from -64 to 256: it stands upright then.
    expect(at(turn(trees, quarter))).toEqual([
      [128, -64],
      [128, 128],
      [118, 36],
    ]);
    expect(at(turnedBy(trees, quarter, quarter, quarter, quarter))).toEqual([
      [0, 0],
      [192, 0],
      [100, 10],
    ]);
    expect(at(ghostsOf(trees, { by: [40, 20], turn: 0 }))).toEqual([
      [64, 0],
      [256, 0],
      [164, 10],
    ]);
  });

  it("is a way to face, by quarters or not at all", () => {
    const facings = (turns: TypeLimits["turns"]) =>
      [40, 50].map((by) => {
        const [thing] = turn(kitWith(limitsOf(4, 4, { turns })), (by * Math.PI) / 180);
        return Math.round(((thing?.facing ?? 0) * 180) / Math.PI);
      });
    expect(facings("freely")).toEqual([310, 320]);
    expect(facings("quarters")).toEqual([270, 0]);
    expect(facings("never")).toEqual([270, 270]);
  });

  it("is no way to lean: a tree that is tilted twice, turned or mirrored leans as asked for", () => {
    const tree = footman({
      kind: "destructable",
      facing: south,
      ...limitsOf(4, 4, { turns: "never" }),
    });
    const topOf = (thing: PlacedThing) =>
      axesOf(thing)[2].map((each) => Math.round(each * 100) / 100 + 0);
    const twice = tilted(tilted(tree, "east", Math.PI / 4), "north", Math.PI / 4);
    expect([twice.facing, topOf(twice)]).toEqual([south, [0.5, -0.71, 0.5]]);
    expect(topOf(tilted(tree, "east", (100 * Math.PI) / 180))).toEqual([0, -0.98, -0.17]);
    const [turned] = turn(kitWith(tilted(tree, "east", Math.PI / 6)), quarter);
    expect(turned && topOf(turned)).toEqual([0.5, 0, 0.87]);
  });

  it("is a size, as it is drawn", () => {
    const scales = { least: 0.8, most: 1.2, own: 2, classic: 2 };
    const lilypad = {
      scaleX: 2.4,
      scaleY: 2.4,
      scaleZ: 2.4,
      scale: 4,
      ...limitsOf(0, 0, { scales }),
    };
    const sizes = (thing: Partial<PlacedThing>, x: number, y: number, z: number) =>
      ghostsOf(kitWith(thing), { by: [0, 0], turn: 0, size: [x, y, z] }).flatMap(
        ({ scaleX, scaleY, scaleZ }) => [scaleX, scaleY, scaleZ],
      );
    expect(sizes(lilypad, 2, 0.75, 0.5)).toEqual([2.4, expect.closeTo(1.8), 1.6]);
    // Mirrored, and larger than the editor makes anything.
    expect(sizes({ scaleX: -1, scaleY: 20, scaleZ: 1 }, 2, 2, 100)).toEqual([-2, 20, 10]);
  });

  it("are not turned into each other", () => {
    const body = { radius: 0, air: false, across: 4, up: 4, cells: "2".repeat(16) };
    const tree = { body, ...limitsOf(4, 4, { turns: "never" }) };
    const row = kitWith({ x: -128, ...tree }, { x: 0, ...tree }, { x: 128, ...tree });
    const kit = { ...row, tools: { overlap: false } } as Kit;
    expect(fits(kit, { by: [0, 0], turn: quarter })).toBe(true);
    expect(fits(kit, { by: [0, 0], turn: quarter / 2 })).toBe(false);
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
