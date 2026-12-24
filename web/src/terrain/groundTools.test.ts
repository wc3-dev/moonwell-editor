import { describe, expect, it } from "vitest";
import { brushOutline, groundTools, groupTools } from "./groundTools.ts";

describe("the tools", () => {
  it("are each in one group", () => {
    expect(Object.values(groupTools).flat().sort()).toEqual(Object.keys(groundTools).sort());
  });

  it("turn into each other with Shift", () => {
    for (const [tool, { withShift }] of Object.entries(groundTools)) {
      if (withShift) expect(groundTools[withShift].withShift).toBe(tool);
    }
  });
});

describe("what a brush covers", () => {
  const map = { left: 0, bottom: 0 };
  const at = [140, 250] as const;

  it("is around the nearest corner, 2 × size − 1 corners across as World Editor's", () => {
    const corner = (size: number) => brushOutline({ shape: "square", size }, "raise", at, map)[0];
    expect(corner(1)).toEqual([128 - 64, 256 - 64]);
    expect(corner(2)).toEqual([128 - 192, 256 - 192]);
  });

  it("is around the tile there for a ramp", () => {
    const [corner] = brushOutline({ shape: "square", size: 2 }, "ramp", at, map);
    expect(corner).toEqual([192 - 192, 192 - 192]);
  });

  it("is as wide when it is round", () => {
    const outline = brushOutline({ shape: "circle", size: 4 }, "raise", [0, 0], map);
    expect(outline.length).toBeGreaterThanOrEqual(16);
    for (const [x, y] of outline) expect(Math.hypot(x, y)).toBeCloseTo(448);
  });
});
