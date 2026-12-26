import { describe, expect, it } from "vitest";
import { acrossOf, netsOf, pictureFor } from "./circles.ts";

describe("a selection circle", () => {
  it("lies on the ground under each of its corners, with nothing in its middle", () => {
    const circles = [100, 900].map((x) => ({ x, y: 200, across: 128 }));
    const { corners, triangles } = netsOf(circles, (x) => x);
    // Four cells each way, but for the four in the middle.
    expect(triangles).toHaveLength(2 * 12 * 6);
    const of = (circle: number) =>
      Array.from(triangles.subarray(circle * 72, circle * 72 + 72), (at) =>
        Array.from(corners.subarray(at * 5, at * 5 + 5)),
      );
    for (const [circle, { x: middle }] of circles.entries()) {
      for (const [x = 0, y = 0, z, u, v] of of(circle)) {
        expect([z, u, v]).toEqual([x + 5, (x - middle + 64) / 128, 1 - (y - 136) / 128]);
        expect(Math.max(Math.abs(x - middle), Math.abs(y - 200))).toBeGreaterThanOrEqual(32);
      }
    }
  });

  it("is as large as its type says, else as its model is, within bounds", () => {
    const thing = { circle: 0, scaleX: 2, scaleY: 1 };
    expect(acrossOf({ ...thing, circle: 180 }, 40)).toBe(180);
    expect(acrossOf(thing, 60)).toBeCloseTo(156);
    // Round all of a small one, which would hide it else.
    expect([20, 25, 40].map((reach) => acrossOf(thing, reach))).toEqual([80, 100, 112]);
    expect([10, 9000, null].map((reach) => acrossOf(thing, reach))).toEqual([56, 1280, 80]);
  });

  it("has the picture the game gives one of its size", () => {
    expect([72, 100, 101, 300, 301].map(pictureFor)).toEqual([0, 0, 1, 1, 2]);
  });
});
