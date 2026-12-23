import { describe, expect, it } from "vitest";
import {
  isSparse,
  isStill,
  type Loop,
  loopLength,
  momentIn,
  mostAlpha,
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
    expect(mostAlpha(animation, 0)).toBe(1);
  });

  it("samples a sequence of no length once, and a long one at most 120 times, spread over all of it", () => {
    expect(sampleAnimation(model(loop(5, 5))).frames).toBe(1);
    const sampled = model(loop(0, 20000));
    const long = sampleAnimation(sampled);
    expect(long.frames).toBe(120);
    expect(long.rate).toBeCloseTo(6, 6); // 120 frames over 20 seconds
    expect(sampled.moments.at(-1)?.at).toBeCloseTo(20000 - 1000 / 6, 3);
    expect(isSparse(long)).toBe(true);
    const short = sampleAnimation(model(loop(0, 100)));
    expect(short.rate).toBe(sampleRate);
    expect(isSparse(short)).toBe(false);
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
  });

  it("is the longest global one's where the sequence keeps still", () => {
    expect(loopLength(1000, false, [2300, 400])).toBe(2300);
    expect(loopLength(0, false, [400])).toBe(400);
  });
});
