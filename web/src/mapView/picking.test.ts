import { describe, expect, it } from "vitest";
import { modelFragment } from "./gl/modelShader.ts";
import { paintOf } from "./gl/regions.ts";
import { colorToNumber, regionAt } from "./picking.ts";
import { readTerrain } from "./terrain.ts";
import { regionMark, terrainBytes } from "./testing.ts";

describe("a colour of the pick pass", () => {
  it("is the number that the shader has painted in it, and none where it has painted nothing", () => {
    const painted = /color = vec4\((.*), 255\.0\) \/ 255\.0;/.exec(modelFragment)?.[1];
    const bytesOf = new Function(
      "number",
      "float",
      `return [${painted?.replace(/\b(\d+)u\b/g, "$1")}];`,
    );
    for (const n of [1, 255, 256, 70000, 2 ** 24 - 1]) {
      const [r, g, b] = bytesOf(n, Number);
      expect(colorToNumber(r, g, b, 255)).toBe(n);
    }
    expect(colorToNumber(0, 0, 0, 0)).toBe(0);
    expect(colorToNumber(5, 0, 0, 0)).toBe(0); // not drawn by the pick pass
  });
});

describe("regionAt", () => {
  it("gives the smallest region that holds the point", () => {
    const outer = regionMark({ name: "Outer", right: 1000, top: 1000 });
    const inner = regionMark({ name: "Inner", left: 100, bottom: 100, right: 300, top: 300 });
    expect(regionAt([outer, inner], 200, 200)?.name).toBe("Inner");
    expect(regionAt([outer, inner], 900, 900)?.name).toBe("Outer");
    expect(regionAt([outer, inner], 2000, 0)).toBeNull();
  });

  it("gives that of two as large which is painted over the other", () => {
    const one = regionMark();
    const two = regionMark({ number: 2, left: 128, right: 640 });
    const terrain = readTerrain(
      terrainBytes(9, 9, () => 0),
      0,
      0,
    );
    const painted = paintOf([one, two], new Set(), terrain);
    // In the cell from 256, 0 on: eight cells of four places each before it.
    const top = painted?.cells.subarray(32, 36).findLast((place) => place > 0) ?? 0;
    expect(painted?.list[(top - 1) * 4]).toBe(two.left);
    expect(regionAt([one, two], 270, 10)).toBe(two);
  });
});
