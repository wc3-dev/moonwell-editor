import { describe, expect, it } from "vitest";
import type { WaterLook } from "../../bridge/index.ts";
import { wholeOf } from "../terrain.ts";
import { glslFunction } from "./testing.ts";
import { surfaceOf, waterFragment, waterFramePaths } from "./water.ts";

const look: WaterLook = {
  texture: "ReplaceableTextures\\Water\\Water",
  frames: 45,
  rate: 15,
  shallowMin: 0,
  shallowMax: 0,
  deepMin: 0,
  deepMax: 0,
  shore: null,
  lit: true,
  hd: null,
  tint: -1,
};

describe("surfaceOf", () => {
  it("is each corner's surface and its light, none at the first corner of a dark tile", () => {
    // Two tiles, the right one dark; the last column's corners are as the tile before them.
    const terrain = {
      columns: 3,
      rows: 2,
      water: Float32Array.from([10, 20, Number.NaN, 40, 50, 60]),
      tiles: Uint8Array.from([9, 11]),
    };
    const corners = surfaceOf(terrain, wholeOf(terrain));
    expect(Array.from(corners)).toEqual([10, 1, 20, 0, 0, 0, 40, 1, 50, 0, 60, 0]);

    terrain.water.fill(7);
    surfaceOf(terrain, { left: 1, bottom: 1, right: 2, top: 1 }, corners);
    expect(Array.from(corners)).toEqual([10, 1, 20, 0, 0, 0, 40, 1, 7, 0, 7, 0]);
  });
});

describe("waterFramePaths", () => {
  it("gives Classic water's frames, the first first", () => {
    const paths = waterFramePaths(look, true, false);
    expect(paths).toHaveLength(45);
    expect(paths[0]).toBe("ReplaceableTextures\\Water\\Water00.blp");
    expect(paths[44]).toBe("ReplaceableTextures\\Water\\Water44.blp");
  });

  it("gives the first alone in HD and Definitive Edition, whose water only has its colour", () => {
    expect(waterFramePaths(look, true, true)).toEqual(["ReplaceableTextures\\Water\\Water00.blp"]);
  });

  it("gives none for a map without water", () => {
    expect(waterFramePaths(look, false, false)).toEqual([]);
    expect(waterFramePaths(look, false, true)).toEqual([]);
  });
});

describe("the water's shader", () => {
  it("has Classic's water as bright outside as inside where the dark outside is not to show", () => {
    const light = glslFunction(waterFragment, "cornerLight");
    // By how much of its light a corner has, and whether the dark shows.
    const all = [
      [0, 1],
      [0.5, 1],
      [1, 1],
      [0, 0],
      [0.5, 0],
      [1, 0],
    ] as const;
    expect(all.map(([seen, dark]) => light(seen, dark))).toEqual([0, 0.5, 1, 1, 1, 1]);
    expect(waterFragment).toContain("flow.rgb * cornerLight(seen, darkShown.y)");
  });

  it("shows HD's water in its own colour without light, and not in that of the table for how bright it is lit", () => {
    expect(waterFragment).toMatch(/unlit \? ownWater\(body\) : deepWater\(body\)/);
  });
});
