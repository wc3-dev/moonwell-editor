import { describe, expect, it } from "vitest";
import {
  framesOf,
  isStill,
  type Loop,
  loopLength,
  momentIn,
  type Sampled,
  sampleAnimation,
  sampleRate,
} from "./animation.ts";
import type { ModelNode } from "./nodes.ts";
import type { Moment } from "./tracks.ts";

const loop = (from: number, to: number, length = to - from): Loop => ({
  from,
  to,
  hold: null,
  globals: [],
  length,
});

/** A model of two nodes, the second moving 1 along x a millisecond, and one look that hides from 50 milliseconds on. */
function model(way: Loop): Sampled & { moments: Moment[] } {
  const moments: Moment[] = [];
  const nodes: ModelNode[] = [
    { ObjectId: 0 },
    {
      ObjectId: 1,
      Flags: 8,
      Translation: {
        LineType: 1,
        Keys: [
          { Frame: way.from, Vector: [0, 0, 0] },
          { Frame: way.to, Vector: [way.to - way.from, 0, 0] },
        ],
      },
    },
  ];
  return {
    loop: way,
    nodes,
    bones: [[0], [1]],
    stepped: [],
    looks: 1,
    moments,
    look(moment, into) {
      moments.push(moment);
      into.set([1, 0.5, 0, moment.at - way.from >= 50 ? 0 : 1]);
    },
  };
}

describe("sampleAnimation", () => {
  it("samples the sequence at the view's rate, from its start", () => {
    const sampled = model(loop(1000, 1100));
    const animation = sampleAnimation(sampled);
    expect(animation.frames).toBe(Math.ceil((100 * sampleRate) / 1000));
    expect(sampled.moments[0]?.at).toBe(1000);
    expect(sampled.moments[1]?.at).toBeCloseTo(1000 + 1000 / sampleRate, 3);
  });

  it("keeps each bone's matrix as three rows a frame, then the point it turns to the camera about, and how", () => {
    const { poses } = sampleAnimation(model(loop(0, 100)));
    const texel = (frame: number, bone: number, t: number) =>
      Array.from(
        poses.subarray(((frame * 2 + bone) * 4 + t) * 4, ((frame * 2 + bone) * 4 + t) * 4 + 4),
      );
    expect(texel(0, 0, 0)).toEqual([1, 0, 0, 0]);
    expect(texel(0, 0, 2)).toEqual([0, 0, 1, 0]);
    expect(texel(0, 0, 3)).toEqual([0, 0, 0, 0]);
    expect(texel(1, 1, 0)[3]).toBeCloseTo(1000 / sampleRate, 3);
    expect(texel(1, 1, 1)).toEqual([0, 1, 0, 0]);
    expect(texel(1, 1, 3)[0]).toBeCloseTo(1000 / sampleRate, 3);
    expect(texel(1, 1, 3)[3]).toBe(1);
  });

  it("moves a set of bones by their mean", () => {
    const { poses, bones } = sampleAnimation({ ...model(loop(0, 100)), bones: [[0, 1], []] });
    expect(bones).toBe(2);
    // The second frame: 32 numbers a frame, the first set's x by half of what the second bone moves.
    expect(poses[32 + 3]).toBeCloseTo(1000 / sampleRate / 2, 3);
    expect(Array.from(poses.subarray(16, 28))).toEqual([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0]);
  });

  it("keeps what else changes a frame", () => {
    const animation = sampleAnimation(model(loop(0, 100)));
    expect(Array.from(animation.values.subarray(0, 4))).toEqual([1, 0.5, 0, 1]);
    expect(animation.values.at(-1)).toBe(0);
  });

  it("samples a sequence of no length once, and a long one less often, spread over all of it", () => {
    expect(sampleAnimation(model(loop(5, 5))).frames).toBe(1);
    const sampled = model(loop(0, 10000));
    const long = sampleAnimation(sampled);
    expect(long.frames).toBe(120);
    expect(long.rate).toBeCloseTo(12, 6); // 120 frames over 10 seconds
    // The last frame's start, and its end after it, which is not the first one's start again.
    expect(sampled.moments.at(-2)?.at).toBeCloseTo(10000 - 1000 / 12, 3);
    expect(sampled.moments.at(-1)?.at).toBe(10000);
    expect([long.stride, long.poseFrames, long.values.length]).toEqual([1, 121, 121 * 4]);
    const short = sampleAnimation(model(loop(0, 100)));
    expect(short.rate).toBe(sampleRate);
    expect([short.stride, short.poseFrames]).toEqual([0, 3]);
  });

  it("samples one ten times a second at least, up to a hundred seconds", () => {
    const framesIn = (seconds: number) => framesOf({ length: seconds * 1000 });
    expect(framesIn(60)).toEqual({ frames: 600, rate: 10 });
    expect(framesIn(200)).toEqual({ frames: 1000, rate: 5 });
  });

  it("keeps how each frame ends of a long loop in which something comes round", () => {
    // Two rounds of a sequence of three seconds.
    const long = sampleAnimation(model(loop(0, 3000, 6000)));
    expect([long.frames, long.stride, long.poseFrames]).toEqual([120, 2, 240]);
    const x = (row: number) => long.poses[(row * 2 + 1) * 4 * 4 + 3];
    // Frame 59 goes to the end of the first round, and frame 60 starts the second.
    expect([118, 119, 120, 121].map(x)).toEqual([2950, 3000, 0, 50]);
    expect(x(239)).toBe(3000);
  });

  it("keeps how a node is turned that faces the camera about one axis, the same way from frame to frame", () => {
    // Once and a half round about x, which its own upright axis goes along with.
    const Keys = Array.from({ length: 7 }, (_, step) => {
      const half = (step * Math.PI) / 4;
      return { Frame: step * 1000, Vector: [Math.sin(half), 0, 0, Math.cos(half)] };
    });
    const nodes: ModelNode[] = [
      { ObjectId: 0, Flags: 64, Rotation: { LineType: 1, Keys } },
      { ObjectId: 1, Parent: 0 },
    ];
    const { boneTexels, poses, poseFrames } = sampleAnimation({ ...model(loop(0, 6000)), nodes });
    expect([boneTexels, poseFrames]).toEqual([5, 121]);
    const turn = (row: number) => poses.subarray((row * 2 + 1) * 20 + 16, (row * 2 + 1) * 20 + 20);
    for (let row = 1; row < poseFrames; row++) {
      const alike = turn(row).reduce((sum, part, at) => sum + part * (turn(row - 1)[at] ?? 0), 0);
      expect(alike).toBeGreaterThan(0.99);
    }
  });

  it("keeps one frame of a model that keeps still", () => {
    const still = { ...model(loop(0, 1000)), nodes: [], look: () => {} };
    const animation = sampleAnimation(still);
    expect(animation.frames).toBe(1);
    expect(animation.poses).toHaveLength(2 * 12);
    expect(isStill(animation.poses, 1)).toBe(true);
  });
});

describe("momentIn", () => {
  it("goes round in its sequence while its global sequences run on", () => {
    expect(momentIn({ ...loop(100, 300), length: 600 }, 450)).toMatchObject({ at: 150, time: 450 });
    expect(momentIn(loop(100, 100), 450).at).toBe(100);
    expect(momentIn({ ...loop(100, 300), hold: 300 }, 450)).toMatchObject({
      at: 300,
      held: true,
      time: 450,
    });
  });
});

describe("loopLength", () => {
  it("is the sequence's own, without global sequences", () => {
    expect(loopLength(1000, true, [])).toBe(1000);
  });

  it("goes on until the global sequences have come round too", () => {
    expect(loopLength(1000, true, [1500])).toBe(3000);
    expect(loopLength(1000, true, [500, 250])).toBe(1000);
    expect(loopLength(1000, true, [2990])).toBe(3000);
  });

  it("covers the longest one where they never do, eight rounds at most", () => {
    expect(loopLength(1000, true, [2371, 1713])).toBe(3000);
    expect(loopLength(1000, true, [60111])).toBe(8000);
    // Nor more of them than half a minute has.
    expect(loopLength(7000, true, [60111])).toBe(28000);
    expect(loopLength(50000, true, [60111])).toBe(50000);
  });

  it("is the longest global one's where the sequence keeps still", () => {
    expect(loopLength(1000, false, [2300, 400])).toBe(2300);
    expect(loopLength(0, false, [400])).toBe(400);
  });
});
