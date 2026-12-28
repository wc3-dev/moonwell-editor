import { quat, vec3 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { facing, type ModelNode, motionOf, posesAt, withParents } from "./nodes.ts";
import type { Moment, Track } from "./tracks.ts";

const moment = (at: number): Moment => ({
  from: 0,
  to: 100,
  at,
  held: false,
  globals: [500],
  time: at,
});

const track = (...keys: [number, number[]][]): Track => ({
  LineType: 1,
  Keys: keys.map(([Frame, Vector]) => ({ Frame, Vector })),
});

const still = (vector: number[]) => track([0, vector]);

const quarter = [0, 0, Math.SQRT1_2, Math.SQRT1_2];

const node = (id: number, more: Partial<ModelNode> = {}): ModelNode => ({
  ObjectId: id,
  PivotPoint: [0, 0, 0],
  ...more,
});

const moved = (matrix: Parameters<typeof vec3.transformMat4>[2], point: [number, number, number]) =>
  Array.from(
    vec3.transformMat4(vec3.create(), point, matrix),
    (part) => Math.round(part * 1e4) / 1e4 + 0,
  );

describe("posesAt", () => {
  it("turns and scales a node about its pivot, then as its parent is", () => {
    const nodes = [
      node(0, { Translation: still([0, 0, 5]) }),
      node(1, {
        Parent: 0,
        PivotPoint: [10, 0, 0],
        Rotation: still(quarter),
        Scaling: still([2, 2, 2]),
      }),
    ];
    const pose = posesAt(nodes, moment(0));
    expect(moved(pose(1).matrix, [10, 0, 0])).toEqual([10, 0, 5]);
    expect(moved(pose(1).matrix, [11, 0, 0])).toEqual([10, 2, 5]);
    expect(pose(1).facing).toBe(facing.none);
  });

  it("goes between a track's keys with the moment", () => {
    const nodes = [node(0, { Translation: track([0, [0, 0, 0]], [100, [10, 0, 0]]) })];
    expect(moved(posesAt(nodes, moment(50))(0).matrix, [0, 0, 0])).toEqual([5, 0, 0]);
  });

  it("leaves out its parent's scale or turn where its flags say so", () => {
    const parent = node(0, { Rotation: still(quarter), Scaling: still([2, 2, 2]) });
    const child = (Flags: number) => node(1, { Parent: 0, Flags });
    const at = (Flags: number) =>
      moved(posesAt([parent, child(Flags)], moment(0))(1).matrix, [1, 0, 0]);
    expect(at(0)).toEqual([0, 2, 0]);
    expect(at(4)).toEqual([0, 1, 0]);
    expect(at(2)).toEqual([2, 0, 0]);
    expect(at(6)).toEqual([1, 0, 0]);
  });

  it("goes where its parent takes it without the scale of its parent, also where that is 0", () => {
    const at = (scale: number) => {
      const nodes = [
        node(0, { Rotation: still(quarter), Scaling: still([scale, scale, scale]) }),
        node(1, { Parent: 0, PivotPoint: [10, 0, 0], Translation: still([2, 0, 0]), Flags: 4 }),
        node(2, { Parent: 1, PivotPoint: [11, 0, 0] }),
      ];
      const pose = posesAt(nodes, moment(0));
      return [moved(pose(1).matrix, [11, 0, 0]), moved(pose(2).matrix, [11, 0, 0])];
    };
    // Its pivot is 12 along its parent's x, times the parent's scale, and 1 is left of it.
    expect(at(2)).toEqual([
      [0, 25, 0],
      [0, 25, 0],
    ]);
    expect(at(0)).toEqual([
      [0, 1, 0],
      [0, 1, 0],
    ]);
  });

  it("faces the camera also where it does not take its parent's turn", () => {
    const nodes = [
      node(0, { Rotation: still(quarter) }),
      node(1, { Parent: 0, PivotPoint: [10, 0, 0], Flags: 8 | 2 }),
      node(2, { Parent: 0, PivotPoint: [10, 0, 0], Flags: 8 | 2 | 4 }),
    ];
    const pose = posesAt(nodes, moment(0));
    for (const id of [1, 2]) expect(moved(pose(id).matrix, [11, 0, 0])).toEqual([1, 10, 0]);
  });

  it("gives a node that faces the camera without its parent's turn, and the point it turns about", () => {
    const nodes = [
      node(0, { Rotation: still(quarter) }),
      node(1, { Parent: 0, PivotPoint: [10, 0, 0], Flags: 8 }),
      node(2, { Parent: 1, PivotPoint: [12, 0, 0] }),
    ];
    const pose = posesAt(nodes, moment(0));
    expect(pose(1).facing).toBe(facing.full);
    expect(Array.from(pose(1).about, Math.round)).toEqual([0, 10, 0]);
    // A point 1 along x from its pivot stays that far along x: the card turns that toward the camera.
    expect(moved(pose(1).matrix, [11, 0, 0])).toEqual([1, 10, 0]);
    // What hangs on it turns with it, about the same point.
    expect(pose(2).facing).toBe(facing.full);
    expect(Array.from(pose(2).about, Math.round)).toEqual([0, 10, 0]);
    expect(moved(pose(2).matrix, [12, 0, 0])).toEqual([2, 10, 0]);
  });

  it("tells a node that turns about one of its axes to face the camera", () => {
    const pose = posesAt([node(0, { Flags: 64 }), node(1, { Flags: 16 })], moment(0));
    expect(pose(0).facing).toBe(facing.roundZ);
    expect(pose(1).facing).toBe(facing.roundX);
  });

  it("hands down how a node is turned itself that faces the camera about one axis", () => {
    const lying = [Math.SQRT1_2, 0, 0, Math.SQRT1_2];
    const turnedBy = (Flags: number, more: Partial<ModelNode> = {}) => {
      const nodes = [
        node(0, { Rotation: still(quarter) }),
        node(1, { Parent: 0, Flags, ...more }),
        // What hangs on it has a turn of its own, which does not count.
        node(2, { Parent: 1, Rotation: still(lying) }),
      ];
      const pose = posesAt(nodes, moment(0));
      expect([...pose(2).turned]).toEqual([...pose(1).turned]);
      return (...axis: [number, number, number]) =>
        Array.from(
          vec3.transformQuat(vec3.create(), axis, pose(2).turned),
          (part) => Math.round(part) + 0,
        );
    };
    for (const flag of [16, 32, 64]) {
      const turned = turnedBy(flag);
      expect([turned(1, 0, 0), turned(0, 1, 0), turned(0, 0, 1)]).toEqual([
        [0, 1, 0],
        [-1, 0, 0],
        [0, 0, 1],
      ]);
    }
    // A mirrored one: its x axis, which is to face the camera, is on the other side.
    const mirrored = turnedBy(64, { Scaling: still([-1, 1, 1]) });
    expect([mirrored(1, 0, 0), mirrored(0, 0, 1)]).toEqual([
      [0, -1, 0],
      [0, 0, 1],
    ]);
    expect(
      quat.length(
        posesAt([node(0, { Flags: 64, Scaling: still([0, 0, 0]) })], moment(0))(0).turned,
      ),
    ).toBeLessThanOrEqual(1);
  });

  it("ends when two nodes name each other as parents", () => {
    const pose = posesAt([node(0, { Parent: 1 }), node(1, { Parent: 0 })], moment(0));
    expect(moved(pose(0).matrix, [1, 2, 3])).toEqual([1, 2, 3]);
  });
});

describe("withParents", () => {
  it("adds the nodes that those given hang on", () => {
    const nodes = [node(0), node(1, { Parent: 0 }), node(2, { Parent: 1 }), node(3)];
    expect([...withParents(nodes, [2])].sort()).toEqual([0, 1, 2]);
  });
});

describe("motionOf", () => {
  it("tells whether nodes move with their sequence, and the global sequences they go by", () => {
    const swing = track([0, [0, 0, 0]], [100, [1, 0, 0]]);
    const nodes = [
      node(0, { Translation: swing }),
      node(1, { Translation: { ...swing, GlobalSeqId: 0 } }),
      node(2, { Translation: still([1, 2, 3]) }),
    ];
    expect(motionOf(nodes, [0], moment(0))).toMatchObject({ moves: true, own: true });
    expect(motionOf(nodes, [1], moment(0))).toEqual({
      moves: true,
      own: false,
      globals: new Set([0]),
    });
    expect(motionOf(nodes, [2], moment(0)).moves).toBe(false);
  });
});
