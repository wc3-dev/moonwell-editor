import { describe, expect, it } from "vitest";
import { type Body, type PlacedThing, pathingRules } from "../bridge/index.ts";
import { footman, limitsOf } from "../mapView/testing.ts";
import { isBarred, marked, Room } from "./room.ts";

const texture = (across: number, up: number, cells = "2".repeat(across * up)): Body => ({
  radius: 0,
  air: false,
  across,
  up,
  cells,
});
const circle = (radius: number, air = false): Body => ({ ...texture(0, 0), radius, air });
/** World Editor's trees face south. */
const south = Math.PI * 1.5;

let last = 0;
const thing = (body: Body | null, x: number, y: number, facing = south): PlacedThing =>
  footman({ number: ++last, body, x, y, facing });
/** One that turns with its picture. */
const doodad = (body: Body, x: number, y: number, facing = south): PlacedThing => ({
  ...thing(body, x, y, facing),
  kind: "destructable",
});
const tree = (x: number, y: number) => doodad(texture(4, 4), x, y);
const has = (there: PlacedThing[], one: PlacedThing) => new Room(there).has(one);

describe("room for a thing", () => {
  it("is right beside a tree, but not on any of its cells", () => {
    const there = [tree(0, 0)];
    const at = (x: number, y: number) => has(there, tree(x, y));
    expect([at(0, 0), at(64, 64), at(-64, 0)]).toEqual([false, false, false]);
    expect([at(128, 0), at(64, -128), at(-128, 0)]).toEqual([true, true, true]);
  });

  // Three cells of an L: at the bottom left, the bottom right and the top left.
  const corner = texture(2, 2, "2220");
  const single = (x: number, y: number) => doodad(texture(1, 1), x, y);
  /** The cells around the middle of a thing that are free, from the bottom left on. */
  const freeAround = (there: PlacedThing) =>
    [single(-16, -16), single(16, -16), single(-16, 16), single(16, 16)].map((each) =>
      has([there], each),
    );

  it("goes by the cells that a texture has, turned as the thing is", () => {
    const free = (facing: number) => freeAround(doodad(corner, 0, 0, facing));
    expect(free(south)).toEqual([false, false, false, true]);
    // A quarter counter-clockwise takes the top right to the top left.
    expect(free(0)).toEqual([false, false, true, false]);
    expect(free(Math.PI / 2)).toEqual([true, false, false, false]);
    expect(free(Math.PI)).toEqual([false, true, false, false]);
  });

  it("goes by a building's cells as they lie, however it faces", () => {
    for (const facing of [south, 0, Math.PI / 2, Math.PI]) {
      expect(freeAround(thing(corner, 0, 0, facing))).toEqual([false, false, false, true]);
    }
  });

  it("is between units no nearer than their circles", () => {
    const there = [thing(circle(31), 0, 0)];
    expect(has(there, thing(circle(16), 46, 0))).toBe(false);
    expect(has(there, thing(circle(16), 47, 0))).toBe(true);
  });

  it("is for a unit wherever it can walk, and in the air over all but what flies", () => {
    const walked = thing(texture(4, 4, "1".repeat(16)), 512, 0);
    const there = [tree(0, 0), walked, thing(circle(20, true), 0, 512)];
    const [footed, flying] = [circle(16), circle(16, true)];
    expect(has(there, thing(footed, 0, 0))).toBe(false);
    expect([has(there, thing(footed, 79, 0)), has(there, thing(footed, 80, 0))]).toEqual([
      false,
      true,
    ]);
    // Past a corner the square around it counts, and not the circle.
    expect([has(there, thing(footed, 79, 79)), has(there, thing(footed, 80, 79))]).toEqual([
      false,
      true,
    ]);
    expect(has(there, thing(footed, 512, 0))).toBe(true);
    expect(has(there, thing(flying, 0, 0))).toBe(true);
    expect(has(there, thing(flying, 30, 512))).toBe(false);
    expect(has(there, thing(footed, 0, 512))).toBe(true);
    // And the other way round.
    expect(has([thing(footed, 0, 0)], tree(0, 0))).toBe(false);
    expect(has([thing(footed, 0, 0)], thing(walked.body, 0, 0))).toBe(true);
  });

  it("is not over a doodad that nothing flies over for what does", () => {
    const spire = { ...thing(texture(2, 1, "62"), 0, 16), kind: "doodad" } as const;
    const flying = circle(16, true);
    expect(has([spire], thing(flying, 0, 16))).toBe(false);
    expect(has([spire], thing(flying, 16, 16))).toBe(true);
    expect(has([{ ...spire, kind: "destructable" }], thing(flying, 0, 16))).toBe(true);
  });

  it("is everywhere for what takes none", () => {
    expect(has([tree(0, 0)], thing(null, 0, 0))).toBe(true);
    expect(has([thing(null, 0, 0)], tree(0, 0))).toBe(true);
  });

  it("is found across the squares the things are kept in", () => {
    const there = [thing(texture(32, 32), 500, 500)];
    expect(has(there, tree(1088, 0))).toBe(true);
    expect(has(there, tree(960, 64))).toBe(false);
    expect(has([tree(960, 64)], thing(texture(32, 32), 500, 500))).toBe(false);
  });
});

describe("things that go elsewhere", () => {
  it("may go on standing in what they stood in, but in nothing more", () => {
    const [one, under, other] = [tree(0, 0), tree(64, 0), tree(256, 0)];
    const room = new Room([one, under, other]);
    const to = (x: number) => room.lets([one], [{ ...one, x }], new Set([one.number]));
    expect([to(64), to(128), to(192), to(-64)]).toEqual([true, true, false, true]);
  });

  it("do not get in each other's way", () => {
    const pair = [tree(0, 0), tree(128, 0)];
    const moved = pair.map((each) => ({ ...each, x: each.x + 128 }));
    const room = new Room(pair);
    const going = new Set(pair.map(({ number }) => number));
    expect(room.lets(pair, moved, going)).toBe(true);
    // But they do not come to stand in each other.
    const closer = pair.map((each) => ({ ...each, x: each.x / 2 }));
    expect([room.lets(pair, closer, going), room.lets(closer, closer, going)]).toEqual([
      false,
      true,
    ]);
  });
});

describe("ground that is barred to a thing", () => {
  const { cliff, notWalkable, notBuildable, water } = pathingRules;
  /**
   * Every other ground is 512 further to the east: plain, unbuildable, shallow, deep, a cliff, a bridge, one with blight, and off the
   * map.
   */
  const cells = [0x40, 0x48, 0x08, 0x0a, 0xca, 0x00, 0x20];
  const view = { pathingAt: (x: number) => cells[Math.floor(x / 512)] ?? null };
  const site = (...there: PlacedThing[]) => ({ room: new Room(there), view });
  const kept = (bars: number, one: PlacedThing) => ({ ...one, limits: limitsOf({ bars }) });
  /** On which of them such a thing can stand. */
  const standsOn = (bars: number) =>
    [...cells, null].map((_, at) => !isBarred(site(), kept(bars, tree(at * 512 + 256, 0))));

  it("has a bit that its type does not stand on, be it that of a cliff or of water", () => {
    const [yes, no] = [true, false];
    expect(standsOn(0)).toEqual([yes, yes, yes, yes, yes, yes, yes, yes]);
    expect(standsOn(notWalkable)).toEqual([yes, yes, yes, no, no, yes, yes, yes]);
    expect(standsOn(notBuildable)).toEqual([yes, no, no, no, no, yes, yes, yes]);
    expect(standsOn(cliff)).toEqual([yes, yes, yes, yes, no, yes, yes, yes]);
    expect(standsOn(water)).toEqual([yes, yes, no, no, yes, yes, yes, yes]);
    expect(isBarred(site(), tree(4 * 512 + 256, 0))).toBe(false);
  });

  it("counts under every cell of a texture, and in the square around a circle", () => {
    const bars = (one: PlacedThing) => isBarred(site(), kept(notBuildable, one));
    expect([bars(tree(448, 0)), bars(tree(480, 0))]).toEqual([false, true]);
    // Its cells to the right are none of it.
    expect(bars(doodad(texture(4, 1, "2200"), 512, 16))).toBe(false);
    expect([bars(thing(circle(31), 481, 0)), bars(thing(circle(31), 482, 0))]).toEqual([
      false,
      true,
    ]);
    expect([bars(thing(null, 511, 0)), bars(thing(null, 512, 0))]).toEqual([false, true]);
  });

  it("is none where a doodad stands, which has cells as a cliff does", () => {
    const rock = { ...tree(4 * 512 + 256, 0), kind: "doodad" } as const;
    const one = kept(cliff, tree(4 * 512 + 256, 0));
    expect(isBarred(site(rock), one)).toBe(false);
    expect(isBarred(site(rock), { ...one, x: one.x + 32 })).toBe(true);
    expect(isBarred(site({ ...rock, kind: "destructable" }), one)).toBe(true);
  });
});

it("ghosts that cannot stand where they are are red", () => {
  const ghosts = [tree(0, 0), tree(512, 0)];
  const tints = marked(ghosts, ({ x }) => x > 0).map(({ tint }) => tint);
  expect(tints).toEqual([0xff3030, 0xffffff]);
});
