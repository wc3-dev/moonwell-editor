import { describe, expect, it } from "vitest";
import type { GroundTool } from "../bridge/index.ts";
import { brushOutline, groundTools, groupTools, toolWith } from "./groundTools.ts";

describe("the tools", () => {
  it("are each offered once, by themselves or as the opposite of another", () => {
    const offered = Object.values(groupTools).flat();
    const all = offered.flatMap((tool) => [tool, groundTools[tool].opposite ?? []].flat());
    expect(all.sort()).toEqual(Object.keys(groundTools).sort());
    expect(offered).toHaveLength(13);
  });

  it("do the opposite with Ctrl, and smooth with Shift where they are for the height", () => {
    const held = (tool: GroundTool, ctrlKey: boolean, shiftKey = false) =>
      toolWith(tool, { ctrlKey, shiftKey });
    for (const tool of Object.keys(groundTools) as GroundTool[]) {
      expect(held(held(tool, true), true)).toBe(tool);
      expect(held(tool, false)).toBe(tool);
    }
    expect([held("raise", true), held("cliffUpTwo", true), held("paint", true)]).toEqual([
      ...["lower", "cliffDownTwo", "paint"],
    ]);
    expect(
      (["raise", "noise", "blight", "cliffUp"] as const).map((of) => held(of, false, true)),
    ).toEqual(["smooth", "smooth", "blight", "cliffUp"]);
  });
});

describe("what a brush covers", () => {
  const map = { left: 0, bottom: 0 };
  const at = [140, 250] as const;

  it("is around the nearest corner, size − 1 corners each way", () => {
    const corner = (size: number) => brushOutline({ shape: "square", size }, "raise", at, map)[0];
    expect(corner(1)).toEqual([128 - 64, 256 - 64]);
    expect(corner(2)).toEqual([128 - 192, 256 - 192]);
  });

  it("is the tile there for a ramp, with any brush", () => {
    const tile = [
      [128, 128],
      [256, 128],
      [256, 256],
      [128, 256],
    ];
    expect(brushOutline({ shape: "square", size: 2 }, "ramp", at, map)).toEqual(tile);
    expect(brushOutline({ shape: "circle", size: 8 }, "ramp", at, map)).toEqual(tile);
  });

  it("is a true circle for a round brush, as wide as the square one", () => {
    for (const size of [1, 2, 8]) {
      const outline = brushOutline({ shape: "circle", size }, "raise", at, map);
      expect(outline.length).toBeGreaterThanOrEqual(32);
      for (const [x, y] of outline) {
        expect(Math.hypot(x - 128, y - 256)).toBeCloseTo((size - 0.5) * 128);
      }
    }
  });

  it("goes around the corners World Editor's round brush covers, as the core counts them", () => {
    const areaOf = (size: number) => {
      const outline = brushOutline({ shape: "worldEditorCircle", size }, "raise", [0, 0], map);
      const twice = outline.reduce((sum, [x, y], index) => {
        const [nextX, nextY] = outline[(index + 1) % outline.length] ?? [x, y];
        return sum + x * nextY - nextX * y;
      }, 0);
      return twice / 2 / 128 ** 2;
    };
    expect([1, 2, 3, 5, 8].map(areaOf)).toEqual([1, 5, 13, 49, 149]);
  });
});
