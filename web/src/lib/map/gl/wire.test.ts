import { describe, expect, it } from "vitest";
import { lineIndices } from "./wire.ts";

describe("lineIndices", () => {
  it("draws the edge two triangles share once", () => {
    expect([...lineIndices([0, 1, 2, 2, 1, 3])]).toEqual([0, 1, 1, 2, 2, 0, 1, 3, 3, 2]);
  });
});
