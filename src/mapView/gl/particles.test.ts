import { describe, expect, it, vi } from "vitest";
import type { MapEmitter } from "../model/emitters.ts";
import { particleCorners, particleVertex, slotFloats } from "./particles.ts";
import { glslFunction } from "./testing.ts";

vi.mock("./program.ts", () => ({
  fullScreen: "",
  shaders: () => [],
  program: () => ({}),
}));

const giving = (change: Partial<MapEmitter>) =>
  ({ births: Float32Array.of(0, 0.5), head: true, tail: false, ...change }) as MapEmitter;

describe("particleCorners", () => {
  it("has four corners a particle, each with its place in the order they are drawn", () => {
    const { corners, indices } = particleCorners(giving({}));
    expect(corners).toHaveLength(2 * 4 * slotFloats);
    expect(Array.from(corners.subarray(0, 2))).toEqual([0, 0]);
    expect(Array.from(corners.subarray(4 * slotFloats, 4 * slotFloats + 2))).toEqual([1, 0]);
    expect(Array.from(indices)).toEqual([0, 1, 2, 2, 1, 3, 4, 5, 6, 6, 5, 7]);
  });

  it("has four more for each one's trail, or only those", () => {
    const both = particleCorners(giving({ tail: true })).corners;
    expect(both).toHaveLength(4 * 4 * slotFloats);
    expect([both[1], both[4 * slotFloats + 1]]).toEqual([0, 1]);
    const trails = particleCorners(giving({ head: false, tail: true })).corners;
    expect(trails).toHaveLength(2 * 4 * slotFloats);
    expect(trails[1]).toBe(1);
  });
});

describe("the particles' shader", () => {
  it("has each copy start at a time of its own, also where nothing but the emitter moves", () => {
    const aheadOf = glslFunction(particleVertex, "aheadOf");
    const starts = (frames: number) => [1, 2, 3].map((copy) => aheadOf(copy, frames, 30, 3));
    // A round of three seconds, and a loop of two.
    expect(starts(1)).toEqual([1.854, 0.708, 2.562].map((each) => expect.closeTo(each, 3)));
    expect(starts(60)).toEqual([1.236, 0.472, 1.708].map((each) => expect.closeTo(each, 3)));
  });

  it("goes through a particle's pictures from the first to the last, also backwards", () => {
    const pageAt = glslFunction(particleVertex, "pageAt");
    const pages = (first: number, last: number, times = 1) => {
      const parts = Array.from({ length: 64 }, (_, part) => pageAt(part / 64, first, last, times));
      return parts.filter((page, at) => page !== parts[at - 1]);
    };
    expect(pages(0, 3)).toEqual([0, 1, 2, 3]);
    expect(pages(3, 0)).toEqual([3, 2, 1, 0]);
    expect(pages(1, 0)).toEqual([1, 0]);
    expect(pages(5, 5)).toEqual([5]);
    expect(pages(5, 4, 2)).toEqual([5, 4, 5, 4]);
  });

  it("has a light shine over its thing by as much more as that is larger", () => {
    const nearerBy = glslFunction(particleVertex, "nearerBy");
    expect([0.5, 1, 3].map((scale) => nearerBy(false, 30, scale, 50, 0.8))).toEqual([15, 30, 90]);
    // One from behind it has the depth of the ground, whatever its size.
    expect([1, 3].map((scale) => nearerBy(true, 0, scale, 42, 0.8))).toEqual([-50, -50]);
  });

  it("keeps a light in view whose nearer place is behind the camera", () => {
    const depthOf = glslFunction(particleVertex, "depthOf");
    expect(depthOf(90, 100)).toBeCloseTo(0.9);
    expect([depthOf(-30, 5), depthOf(-60, -20), depthOf(-40, 0)]).toEqual([-1, -1, -1]);
  });
});
