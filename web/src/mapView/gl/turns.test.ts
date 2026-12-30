import { mat4 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { instanceFloats } from "./batches.ts";
import { inTurn, nearest } from "./turns.ts";

const part = (name: string, middle: [number, number, number], priority = 0) => ({
  name,
  middle,
  priority,
});

describe("inTurn", () => {
  const eye = [0, -1000, 0];
  const names = (parts: ReturnType<typeof part>[], copy: mat4 = mat4.create()) =>
    inTurn(parts, copy, eye).map(({ name }) => name);

  it("has the farthest from the eye first, by where the copy puts it", () => {
    const parts = [part("front", [0, -50, 0]), part("back", [0, 50, 0])];
    expect(names(parts)).toEqual(["back", "front"]);
    // Turned half round, its back is nearer.
    expect(names(parts, mat4.fromZRotation(mat4.create(), Math.PI))).toEqual(["front", "back"]);
  });

  it("has a light that shines over its thing come after all of it", () => {
    const parts = [{ ...part("light", [0, 20, 0]), last: true }, part("body", [0, 0, 0], 1)];
    expect(names(parts)).toEqual(["body", "light"]);
  });

  it("goes by the priority plane before that, and keeps those alike in order", () => {
    const parts = [
      part("top", [0, 50, 0], 1),
      part("a", [0, 0, 0]),
      part("b", [0, 0, 0]),
      part("under", [0, -50, 0], -100),
    ];
    expect(names(parts)).toEqual(["under", "a", "b", "top"]);
  });
});

describe("nearest", () => {
  it("is the copy nearest the eye of those seen", () => {
    const instances = new Float32Array(3 * instanceFloats);
    [500, 100, 300].forEach((x, copy) => {
      instances.set(mat4.fromTranslation(mat4.create(), [x, 0, 0]), copy * instanceFloats);
    });
    const nearestOf = (...kept: number[]) =>
      nearest(instances, Uint32Array.from([...kept, 1]), kept.length, [0, 0, 0])[12];
    expect(nearestOf(0, 1, 2)).toBe(100);
    expect(nearestOf(0, 2)).toBe(300);
    expect(nearestOf(0)).toBe(500);
  });
});
