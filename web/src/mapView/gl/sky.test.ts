import { describe, expect, it } from "vitest";
import { skyFile, skyTurn } from "./sky.ts";

/** The direction in the cubes of `v` on the map. */
function turned(turn: Float32Array, v: [number, number, number]): number[] {
  return [0, 1, 2].map(
    (row) =>
      (turn[row] ?? 0) * v[0] + (turn[row + 3] ?? 0) * v[1] + (turn[row + 6] ?? 0) * v[2] + 0,
  );
}

describe("skyTurn", () => {
  it("points the cubes' +z at the sun and keeps up on their +y side", () => {
    const sun: [number, number, number] = [-0.236, -0.412, 0.88];
    const turn = skyTurn(sun);
    const toSun = turned(turn, sun);
    expect(toSun[0]).toBeCloseTo(0, 5);
    expect(toSun[1]).toBeCloseTo(0, 5);
    expect(toSun[2]).toBeCloseTo(Math.hypot(...sun), 5);
    const up = turned(turn, [0, 0, 1]);
    expect(up[0]).toBeCloseTo(0, 5);
    expect(up[1]).toBeGreaterThan(0);
  });

  it("only sets the map upright without a sun", () => {
    const turn = skyTurn(null);
    expect(turned(turn, [0, 0, 1])).toEqual([0, 1, 0]);
    expect(turned(turn, [0, 1, 0])).toEqual([0, 0, -1]);
    expect(turned(turn, [1, 0, 0])).toEqual([1, 0, 0]);
  });

  it("has an answer for a sun straight overhead", () => {
    for (const part of skyTurn([0, 0, 1])) expect(Number.isFinite(part)).toBe(true);
  });
});

describe("skyFile", () => {
  /** A file of `cubes` cubes 8 texels a side with 2 mipmaps. */
  const file = (cubes: number, format = 72) => {
    const bytes = new Uint8Array(148 + cubes * 6 * (32 + 8));
    const view = new DataView(bytes.buffer);
    bytes.set(new TextEncoder().encode("DDS "), 0);
    bytes.set(new TextEncoder().encode("DX10"), 84);
    view.setUint32(16, 8, true);
    view.setUint32(28, 2, true);
    view.setUint32(128, format, true);
    view.setUint32(140, cubes, true);
    return bytes;
  };

  it("finds every face's mipmaps, cube after cube", () => {
    const sky = skyFile(file(2));
    expect(sky?.side).toBe(8);
    expect(sky?.faces).toHaveLength(12);
    expect(sky?.faces[0]).toEqual([
      { offset: 148, length: 32, side: 8 },
      { offset: 180, length: 8, side: 4 },
    ]);
    expect(sky?.faces[6]?.[0]?.offset).toBe(148 + 6 * 40);
  });

  it("is null for one cube, another format, a cut file and what is no DDS", () => {
    expect(skyFile(file(1))).toBeNull();
    expect(skyFile(file(2, 98))).toBeNull();
    expect(skyFile(file(2).subarray(0, 400))).toBeNull();
    expect(skyFile(new Uint8Array(200))).toBeNull();
  });
});
