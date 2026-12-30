import { describe, expect, it } from "vitest";
import type { Body, PlacedThing } from "../bridge/index.ts";
import { footman } from "../mapView/testing.ts";
import { marked, Room } from "./room.ts";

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
    // Past a corner a circle has room sooner than a square.
    expect(has(there, thing(footed, 76, 76))).toBe(true);
    expect(has(there, thing(footed, 512, 0))).toBe(true);
    expect(has(there, thing(flying, 0, 0))).toBe(true);
    expect(has(there, thing(flying, 30, 512))).toBe(false);
    expect(has(there, thing(footed, 0, 512))).toBe(true);
    // And the other way round.
    expect(has([thing(footed, 0, 0)], tree(0, 0))).toBe(false);
    expect(has([thing(footed, 0, 0)], thing(walked.body, 0, 0))).toBe(true);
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

it("ghosts without room are red", () => {
  const ghosts = [tree(0, 0), tree(512, 0)];
  const tints = marked(ghosts, new Room([tree(64, 0)]), null).map(({ tint }) => tint);
  expect(tints).toEqual([0xff3030, 0xffffff]);
});
