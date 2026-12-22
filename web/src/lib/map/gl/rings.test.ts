import { describe, expect, it } from "vitest";
import { ringTriangles } from "./rings.ts";

describe("ringTriangles", () => {
  it("lies round the point, on the ground under each corner", () => {
    const triangles = ringTriangles(100, 200, 64, (x) => x);
    for (let at = 0; at < triangles.length; at += 3) {
      const [x = 0, y = 0, z = 0] = triangles.slice(at, at + 3);
      const out = Math.hypot(x - 100, y - 200);
      expect(out).toBeGreaterThan(59);
      expect(out).toBeLessThan(64.001);
      expect(z).toBeCloseTo(x + 5);
    }
  });
});
