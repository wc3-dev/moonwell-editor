import { mat4 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { type Batch, instanceFloats } from "./batches.ts";
import { ballsOf, planesOf } from "./culling.ts";
import { Sight } from "./sight.ts";
import { type FakeTexture, fakeGl } from "./testing.ts";

/** Copies of a model that reaches 1, at these places along x. */
function batchAt(...places: number[]) {
  const instances = new Float32Array(places.length * instanceFloats);
  places.forEach((x, copy) => {
    instances.set(mat4.fromTranslation(mat4.create(), [x, 0, 0]), copy * instanceFloats);
  });
  const batch = { instances, count: places.length } as Batch;
  return { batch, balls: ballsOf(instances, places.length, 1) };
}

/** What sees 10 either way of this place along x. */
const around = (x: number): mat4 => mat4.ortho(mat4.create(), x - 10, x + 10, -10, 10, -10, 10);

/** The copies a sight sees of a batch from there, and how often its page has been written since it was made. */
function look(sight: Sight, { batch, balls }: ReturnType<typeof batchAt>, from: mat4) {
  sight.turn(planesOf(from));
  const room = sight.see(batch, balls);
  sight.send();
  const { writes = [] } = (room?.page.texture as unknown as FakeTexture | undefined) ?? {};
  return { copies: room && [...room.kept.subarray(0, room.count)], writes: writes.length };
}

describe("Sight", () => {
  it("sees the copies in view, again once it has moved", () => {
    const sight = new Sight(fakeGl());
    const trees = batchAt(0, 5, 50, 55);
    sight.give(trees.batch);
    expect(look(sight, trees, around(0))).toEqual({ copies: [0, 1], writes: 1 });
    expect(look(sight, trees, around(50))).toEqual({ copies: [2, 3], writes: 2 });
    expect(look(sight, trees, around(300))).toEqual({ copies: [], writes: 2 });
  });

  it("does not look again while it keeps still", () => {
    const sight = new Sight(fakeGl());
    const trees = batchAt(0, 5);
    sight.give(trees.batch);
    look(sight, trees, around(0));
    const { view } = sight;
    // Were they looked through, they would be out of view.
    trees.balls.fill(-100);
    expect(look(sight, trees, around(0))).toEqual({ copies: [0, 1], writes: 1 });
    expect(sight.view).toBe(view);
  });

  it("sees a batch that comes while it keeps still", () => {
    const sight = new Sight(fakeGl());
    const [trees, units] = [batchAt(0), batchAt(5, 60)];
    sight.give(trees.batch);
    look(sight, trees, around(0));
    expect(look(sight, units, around(0)).copies).toBeNull();
    sight.give(units.batch);
    expect(look(sight, units, around(0)).copies).toEqual([0]);
  });

  it("forgets a batch, and looks through one again whose copies reach further", () => {
    const sight = new Sight(fakeGl());
    const [trees, units] = [batchAt(0, 15), batchAt(5)];
    sight.give(trees.batch);
    sight.give(units.batch);
    expect(look(sight, trees, around(0)).copies).toEqual([0]);
    trees.balls.set([6], 3);
    trees.balls.set([6], 7);
    sight.again(trees.batch);
    expect(look(sight, trees, around(0)).copies).toEqual([0, 1]);
    sight.drop(trees.batch);
    expect(look(sight, trees, around(0)).copies).toBeNull();
    expect(look(sight, units, around(0)).copies).toEqual([0]);
  });

  it("forgets what it had", () => {
    const sight = new Sight(fakeGl());
    const trees = batchAt(0);
    sight.give(trees.batch);
    sight.clear();
    expect(look(sight, trees, around(0)).copies).toBeNull();
  });
});
