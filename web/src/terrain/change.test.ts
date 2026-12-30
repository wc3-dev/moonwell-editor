import { describe, expect, it, vi } from "vitest";
import type { MapRect, PlacedThing, TypeLimits } from "../bridge/index.ts";
import { footman, limitsOf } from "../mapView/testing.ts";
import { axesOf, type Change, fits, ghostsOf, make, middleAfter, tilted } from "./change.ts";
import { type Held, someOf } from "./chosen.svelte.ts";
import type { Kit } from "./kit.ts";
import { type Land, quarter } from "./limits.ts";
import { Room } from "./room.ts";

/** A map of 2048 by 2048 around 0, 0 with these things chosen. */
function kitOf(...places: [x: number, y: number][]) {
  return kitWith(places.map(([x, y], at) => footman({ number: at + 1, x, y })));
}

/** The same with some things chosen, whatever stands beside them, on some ground. */
function kitWith(things: PlacedThing[], land: Partial<Land> = {}) {
  const edit = vi.fn(async () => true);
  const edges: MapRect = { left: -1024, bottom: -1024, right: 1024, top: 1024 };
  const view = { edges, groundAt: () => 0, waterAt: () => null, pathingAt: () => null, ...land };
  const coming = someOf(things);
  const kit = {
    ...{ coming, view, edit, tools: { overlap: false, overlaps: {} }, room: new Room(things) },
    inTurn: (make: (held: Held) => unknown) => make({ now: coming, become: () => {} }),
  };
  return kit as unknown as Kit & typeof kit;
}

const placesAfter = (kit: Kit, change: Change) =>
  ghostsOf(kit, change).map(({ x, y }) => [Math.round(x) + 0, Math.round(y) + 0]);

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
  const limits = limitsOf({ cellsX: 4, cellsY: 4, turns: "never" });
  const tree = footman({ number: 1, kind: "destructable", body, limits });
  /** The tree chosen, and another east of it. */
  const kit = {
    ...kitWith([tree]),
    room: new Room([tree, footman({ number: 2, x: 256, body })]),
  } as Kit;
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
  const cells = (cellsX: number, cellsY: number, change: Partial<TypeLimits> = {}) => ({
    limits: limitsOf({ cellsX, cellsY, turns: "quarters", ...change }),
  });
  /** With these doodads chosen. */
  const kitOfDoodads = (...some: Partial<PlacedThing>[]) =>
    kitWith(
      some.map((each, at) => footman({ number: at + 1, kind: "doodad", facing: south, ...each })),
    );
  const turn = (kit: Kit, turn: number) => ghostsOf(kit, { by: [0, 0], turn });
  /** Turns them, one after the other, each from where the one before left them. */
  const turnedBy = (kit: Kit, ...turns: number[]) =>
    turns.reduce((now, by) => kitOfDoodads(...turn(now, by)), kit).coming.things;
  const at = (things: readonly PlacedThing[]) => things.map(({ x, y }) => [x + 0, y + 0]);

  it("is a place on the grid, which four quarter turns bring one back to", () => {
    const granary = kitOfDoodads({ x: 0, y: 32, ...cells(8, 6) });
    expect(at(turn(granary, quarter))).toEqual([[32, 64]]);
    expect(at(turnedBy(granary, quarter, -quarter))).toEqual([[0, 32]]);
    expect(at(turnedBy(granary, quarter, quarter, quarter, quarter))).toEqual([[0, 32]]);
  });

  it("is one that all go to alike, also those that stand anywhere", () => {
    const never = cells(4, 4, { turns: "never" });
    const trees = kitOfDoodads({ x: 0, ...never }, { x: 192, ...never }, { x: 100, y: 10 });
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

  it("is a texture that stays lying as things turn, which come back to their places all the same", () => {
    // A bridge of 5 by 2 squares with a facing of its own, and a building of 2 by 2 (as the core's PlacedThingsTests have them).
    const bridge = { x: 32, y: 0, ...cells(10, 4, { turns: "never" }) };
    const farm = { kind: "unit", x: 256, y: 0, ...cells(4, 4, { turns: "freely" }) } as const;
    const kit = kitOfDoodads(bridge, farm);
    const after = [
      [96, -64],
      [64, 128],
    ];
    expect(at(turn(kit, quarter))).toEqual(after);
    expect(middleAfter(kit, { by: [0, 0], turn: quarter })).toEqual([96, 32]);
    const before = at(kit.coming.things);
    expect(at(turnedBy(kit, quarter, -quarter))).toEqual(before);
    expect(at(turnedBy(kit, quarter, quarter, quarter, quarter))).toEqual(before);
  });

  it("is a way to face, by quarters or not at all", () => {
    const facings = (turns: TypeLimits["turns"]) =>
      [40, 50].map((by) => {
        const [thing] = turn(kitOfDoodads(cells(4, 4, { turns })), (by * Math.PI) / 180);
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
      ...cells(4, 4, { turns: "never" }),
    });
    const topOf = (thing: PlacedThing) =>
      axesOf(thing)[2].map((each) => Math.round(each * 100) / 100 + 0);
    const twice = tilted(tilted(tree, "east", Math.PI / 4), "north", Math.PI / 4);
    expect([twice.facing, topOf(twice)]).toEqual([south, [0.5, -0.71, 0.5]]);
    expect(topOf(tilted(tree, "east", (100 * Math.PI) / 180))).toEqual([0, -0.98, -0.17]);
    const [turned] = turn(kitOfDoodads(tilted(tree, "east", Math.PI / 6)), quarter);
    expect(turned && topOf(turned)).toEqual([0.5, 0, 0.87]);
  });

  it("is a size, as it is drawn", () => {
    const scales = { least: 0.8, most: 1.2, own: 2, classic: 2 };
    const lilypad = {
      scaleX: 2.4,
      scaleY: 2.4,
      scaleZ: 2.4,
      scale: 4,
      ...cells(0, 0, { scales }),
    };
    const sizes = (thing: Partial<PlacedThing>, x: number, y: number, z: number) =>
      ghostsOf(kitOfDoodads(thing), { by: [0, 0], turn: 0, size: [x, y, z] }).flatMap(
        ({ scaleX, scaleY, scaleZ }) => [scaleX, scaleY, scaleZ],
      );
    expect(sizes(lilypad, 2, 0.75, 0.5)).toEqual([2.4, expect.closeTo(1.8), 1.6]);
    // Mirrored, and larger than the editor makes anything.
    expect(sizes({ scaleX: -1, scaleY: 20, scaleZ: 1 }, 2, 2, 100)).toEqual([-2, 20, 10]);
  });

  it("are not turned into each other", () => {
    const body = { radius: 0, air: false, across: 4, up: 4, cells: "2".repeat(16) };
    const tree = { body, ...cells(4, 4, { turns: "never" }) };
    const row = kitOfDoodads({ x: -128, ...tree }, { x: 0, ...tree }, { x: 128, ...tree });
    expect(fits(row, { by: [0, 0], turn: quarter })).toBe(true);
    expect(fits(row, { by: [0, 0], turn: quarter / 2 })).toBe(false);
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
    const kit = kitWith(things);
    const change = { by: [0, 0], turn: 0.5, about: "north" } as const;
    expect(ghostsOf(kit, change).map(({ number }) => number)).toEqual([2]);
  });
});

describe("things on uneven ground and in water", () => {
  const to = (x: number) => ({ by: [x, 0], turn: 0 }) as const;

  it("float on the water where they are dragged to, whatever is under it", () => {
    // The ground climbs from -200 to -40 under the water, which is at 0.
    const land = { groundAt: (x: number) => (x < 0 ? -200 : -40), waterAt: () => 0 };
    const at = (thing: Partial<PlacedThing>) =>
      ghostsOf(kitWith([footman({ x: -512, ...thing })], land), to(1024))[0]?.z;
    const always = limitsOf({ floats: "always" });
    // A lily pad, a flyer, one that walks, and a doodad whose height is fixed.
    expect(at({ kind: "doodad", limits: always })).toBe(0);
    expect(at({ z: 240, limits: always })).toBe(240);
    expect(at({ z: -200, limits: limitsOf() })).toBe(-40);
    expect(at({ kind: "doodad", z: -100 })).toBe(60);
  });

  it("swim only where nothing but ships goes, if they walk too", () => {
    const land = {
      groundAt: () => -60,
      waterAt: () => 0,
      pathingAt: (x: number) => (x > 0 ? 0x0a : 0x08),
    };
    const naga = footman({ x: -512, z: -60, limits: limitsOf({ floats: "whereShipsGo" }) });
    const [ghost] = ghostsOf(kitWith([naga], land), to(1024));
    expect(ghost?.z).toBe(0);
    expect(ghost && ghostsOf(kitWith([ghost], land), to(-1024))[0]?.z).toBe(-60);
  });

  // It climbs by half to the east of 0.
  const slope = { groundAt: (x: number) => Math.max(x, 0) / 2 };

  it("lean with the ground as far as their type lets them", () => {
    const engineOf = (most: number, thing: Partial<PlacedThing> = {}) => {
      const footing = { reach: 20, highest: false, mostPitch: most, mostRoll: most };
      return footman({ x: -512, limits: limitsOf({ footing }), ...thing });
    };
    const lean = (thing: PlacedThing, change: Change) => {
      const [ghost] = ghostsOf(kitWith([thing], slope), change);
      return [ghost?.pitch, ghost?.roll].map((each) => Math.round((each ?? 9) * 1000) / 1000 + 0);
    };
    const half = Math.round(Math.atan(0.5) * 1000) / 1000;
    expect(lean(engineOf(1), to(1024))).toEqual([-half, 0]);
    expect(lean(engineOf(0.1), to(1024))).toEqual([-0.1, 0]);
    const there = engineOf(1, { x: 512, z: 256, pitch: -half });
    expect(lean(there, { by: [0, 0], turn: quarter })).toEqual([0, -half]);
    // Back on level ground.
    expect(lean(there, to(-1024))).toEqual([0, 0]);
    // A doodad keeps its own.
    expect(lean(footman({ kind: "doodad", pitch: 0.3 }), to(512))).toEqual([0.3, 0]);
  });

  it("stand on the highest of the ground around them, as buildings do", () => {
    const footing = { reach: 50, highest: true, mostPitch: 0, mostRoll: 0 };
    const farm = footman({ x: -512, limits: limitsOf({ cellsX: 4, cellsY: 4, footing }) });
    expect(ghostsOf(kitWith([farm], slope), to(1024))[0]).toMatchObject({ x: 512, z: 281 });
  });
});

describe("things of a type with a texture", () => {
  it("that are buildings go to the grid by their cells as they lie, however they face", () => {
    const limits = limitsOf({ cellsX: 4, cellsY: 6 });
    const house = footman({ x: 0, y: 32, facing: 0, limits });
    expect(placesAfter(kitWith([house]), { by: [64, 0], turn: 0 })).toEqual([[64, 32]]);
  });

  it("go by the lines of the grid too when they take up no room, as bridges and stumps", () => {
    const limits = limitsOf({ cellsX: 4, cellsY: 4, turns: "never" });
    const bridge = footman({ kind: "destructable", typeId: "LTbr", body: null, limits });
    expect(placesAfter(kitWith([bridge]), { by: [40, 0], turn: 0 })).toEqual([[64, 0]]);
  });

  it("stay on the map between the lines of the grid", () => {
    const limits = limitsOf({ cellsX: 2, cellsY: 2, turns: "never" });
    const crate = (at: number) =>
      footman({ kind: "destructable", x: at, y: at, facing: 3 * quarter, limits });
    const dragged = (at: number, far: number) =>
      placesAfter(kitWith([crate(at)]), { by: [far, far], turn: 0 });
    expect(dragged(928, 200)).toEqual([[992, 992]]);
    expect(dragged(-928, -200)).toEqual([[-992, -992]]);
    // One that is off the map goes no further off it.
    expect(dragged(1056, 64)).toEqual([]);
  });

  it("stay on the map also when they go by steps that are finer than the grid", () => {
    const limits = limitsOf({ cellsX: 2, cellsY: 2, turns: "never" });
    const crate = footman({ kind: "destructable", x: 992, y: -992, limits });
    // The edge is as near to the place beyond it as to the one inside.
    const after = placesAfter(kitWith([crate]), { by: [32, -32], turn: 0, step: 32 });
    expect(after).toEqual([[992, -992]]);
  });
});
