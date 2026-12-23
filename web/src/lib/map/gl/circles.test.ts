import { describe, expect, it } from "vitest";
import { circleAcross, circlePicture, circleTriangles } from "./circles.ts";

describe("a selection circle", () => {
  it("lies on the ground under each corner, with nothing in the middle", () => {
    const numbers = circleTriangles(100, 200, 128, (x) => x);
    const corners = Array.from({ length: numbers.length / 5 }, (_, i) =>
      numbers.slice(i * 5, i * 5 + 5),
    );
    // Four cells each way, but for the four in the middle.
    expect(corners).toHaveLength(12 * 6);
    for (const [x = 0, y = 0, z, u, v] of corners) {
      expect(z).toBeCloseTo(x + 5);
      expect([u, v]).toEqual([(x - 36) / 128, 1 - (y - 136) / 128]);
    }
  });

  it("is its type's size, else its model's, within bounds", () => {
    const thing = { circle: 0, scaleX: 2, scaleY: 1 };
    expect(circleAcross({ ...thing, circle: 180 }, 40)).toBe(180);
    expect(circleAcross(thing, 40)).toBeCloseTo(104);
    expect(circleAcross(thing, 10)).toBe(56);
    expect(circleAcross(thing, null)).toBe(80);
  });

  it("takes the picture the game gives its size", () => {
    expect([100, 101, 300, 301].map((across) => circlePicture(across).slice(-12))).toEqual(
      ["leSmall.blp", "rcleMed.blp", "rcleMed.blp", "leLarge.blp"].map((end) =>
        expect.stringContaining(end),
      ),
    );
  });
});
