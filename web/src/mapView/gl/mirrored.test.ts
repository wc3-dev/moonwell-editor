import { describe, expect, it } from "vitest";
import { mirroredShares } from "./mirrored.ts";

describe("mirroredShares", () => {
  it("is all of its own colour and no white for a smooth surface seen squarely", () => {
    const [own, white] = mirroredShares(0.98, 0.05);
    expect(own).toBeCloseTo(1, 2);
    expect(white).toBeCloseTo(0, 5);
  });

  it("adds white at a slant, as Schlick's edge does on a smooth surface", () => {
    const [own, white] = mirroredShares(0.3, 0.05);
    expect(white).toBeCloseTo(0.7 ** 5, 2);
    expect(own + white).toBeCloseTo(1, 1);
  });

  it("loses light on a rough surface, whose facets hide each other", () => {
    const [own, white] = mirroredShares(0.8, 0.95);
    expect(own).toBeGreaterThan(0.3);
    expect(own).toBeLessThan(0.5);
    expect(white).toBeLessThan(0.01);
  });
});
