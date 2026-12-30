import { describe, expect, it } from "vitest";
import { groundPoint } from "./groundRay.ts";
import { readTerrain } from "./terrain.ts";
import { terrainBytes } from "./testing.ts";

// A 4 by 4 corner slope rising 128 a tile toward the east: the ground's z is its x.
const slope = readTerrain(
  terrainBytes(4, 4, (i) => (i % 4) * 128),
  0,
  0,
);

describe("groundPoint", () => {
  it("finds the point on a slope within 1", () => {
    // From x 0, z 384, down and east at 45 degrees: z = 384 - x meets z = x at x 192.
    const point = groundPoint(slope, [0, 192, 384], [Math.SQRT1_2, 0, -Math.SQRT1_2]);
    expect(point).not.toBeNull();
    const [x, y, z] = point ?? [0, 0, 0];
    expect(Math.abs(x - 192)).toBeLessThan(1);
    expect(y).toBeCloseTo(192, 3);
    expect(Math.abs(z - x)).toBeLessThan(1);
  });

  it("finds it from far outside the map, where the ray comes over its edge", () => {
    const far = 90_000;
    const way: [number, number, number] = [Math.SQRT1_2, 0, -Math.SQRT1_2];
    const [x = 0, , z = 0] = groundPoint(slope, [100 - far, 192, 100 + far], way) ?? [];
    expect([x, z].map(Math.round)).toEqual([100, 100]);
  });

  it("finds it straight below", () => {
    expect(groundPoint(slope, [128, 192, 100_000], [0, 0, -1])?.map(Math.round)).toEqual([
      128, 192, 128,
    ]);
    expect(groundPoint(slope, [-1, 192, 100_000], [0, 0, -1])).toBeNull();
  });

  it("finds none in front of the map, where the ray goes under its edge", () => {
    const flat = readTerrain(
      terrainBytes(5, 5, () => 0),
      0,
      0,
    );
    // It is as low as the ground 200 south of the map already.
    expect(groundPoint(flat, [256, -700, 500], [0, Math.SQRT1_2, -Math.SQRT1_2])).toBeNull();
    expect(groundPoint(flat, [256, -300, 500], [0, Math.SQRT1_2, -Math.SQRT1_2])).not.toBeNull();
  });

  it("is null for a ray that misses the map", () => {
    expect(groundPoint(slope, [0, 0, 500], [0, 0, 1])).toBeNull();
    expect(groundPoint(slope, [-1000, -1000, 100], [-1, 0, 0])).toBeNull();
  });
});
