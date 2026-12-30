import { describe, expect, it } from "vitest";
import {
  framesOf,
  isStill,
  type Loop,
  loopOver,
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

it("a global sequence is back where it began as a loop ends, and never goes back before", () => {
  const Keys = [0, 1700].map((Frame) => ({ Frame, Vector: [Frame, 0, 0] }));
  const nodes: ModelNode[] = [{ ObjectId: 0, Translation: { LineType: 1, GlobalSeqId: 0, Keys } }];
  const whole = loopOver(1000, [1700], new Set([0]));
  const way = { ...loop(0, 1000), globals: [1700], ...whole };
  const { frames, poses, poseFrames, stride } = sampleAnimation({ ...model(way), nodes });
  expect([way.length, frames, stride]).toEqual([5000, 120, 2]);
  const x = Array.from({ length: poseFrames }, (_, row) => poses[row * 2 * 12 + 3] ?? 0);
  expect([x[0], x.at(-1)]).toEqual([0, expect.closeTo(1700, 3)]);
  // It goes on within each frame, and starts anew three times in all.
  expect(x.every((at, row) => row % 2 === 0 || at > (x[row - 1] ?? 0))).toBe(true);
  expect(x.filter((at, row) => row % 2 === 0 && at < 1)).toHaveLength(3);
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

describe("loopOver", () => {
  const over = (length: number | null, ...globals: number[]) =>
    loopOver(length, globals, new Set(globals.keys()));

  it("is as long as the sequence, without global sequences", () => {
    expect(over(1000)).toMatchObject({ length: 1000, paces: [] });
    // One that nothing goes by does not count.
    expect(loopOver(1000, [1500], new Set()).length).toBe(1000);
  });

  it("goes on until the global sequences have come round too", () => {
    expect(over(1000, 1500)).toMatchObject({ length: 3000, paces: [1] });
    expect(over(1000, 500, 250)).toMatchObject({ length: 1000, paces: [1, 1] });
  });

  it("has them go a little faster or slower to come round just as it ends", () => {
    expect(over(1000, 2990)).toMatchObject({ length: 3000, paces: [2990 / 3000] });
    for (const [own, ...globals] of [
      [1000, 2371, 1713],
      [null, 2300, 400, 1370],
      // The Arcane Sanctum's rings and balls.
      [null, 11667, 13967, 10800, 12067, 12933, 14133, 833, 13000, 16000, 15167, 12267, 2667],
    ] as const) {
      const { length, paces } = over(own, ...globals);
      globals.forEach((global, index) => {
        const pace = paces[index] ?? 0;
        const rounds = (length * pace) / global;
        expect(rounds).toBeCloseTo(Math.round(rounds), 9);
        expect(Math.abs(pace - 1)).toBeLessThan(0.1);
      });
      expect(length % (own ?? 1)).toBe(0);
      expect(length).toBeLessThanOrEqual(100_000);
    }
  });

  it("has one round of a global sequence that is longer than a loop can be", () => {
    const { length, paces } = over(2500, 235333);
    expect(length).toBeGreaterThan(90_000);
    expect(paces).toEqual([235333 / length]);
    expect(over(150_000, 400).length).toBe(150_000);
  });

  it("is the longest global one's where the sequence keeps still", () => {
    expect(over(null, 2400, 400)).toMatchObject({ length: 2400, paces: [1, 1] });
    expect(over(null, 400)).toMatchObject({ length: 400, paces: [1] });
  });

  it("is sampled more often where something goes round quickly in it", () => {
    const framesIn = (quickest: number) => framesOf({ ...over(5000, quickest), length: 20_000 });
    expect([1000, 500, 100].map((quickest) => framesIn(quickest).rate)).toEqual([10, 16, 30]);
    // For no longer than it can be then.
    expect(over(5000, 100, 40_000).length).toBeLessThanOrEqual(33_334);
  });
});
