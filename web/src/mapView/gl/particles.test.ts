import { describe, expect, it, vi } from "vitest";
import type { MapEmitter } from "../model/emitters.ts";
import { particleCorners, slotFloats } from "./particles.ts";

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
