import { describe, expect, it } from "vitest";
import type { WaterLook } from "../../bridge/index.ts";
import { surfaceOf, waterFramePaths } from "./water.ts";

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
    const corners = surfaceOf({
      columns: 3,
      rows: 2,
      water: Float32Array.from([10, 20, Number.NaN, 40, 50, 60]),
      tiles: Uint8Array.from([9, 11]),
    });
    expect(Array.from(corners)).toEqual([10, 1, 20, 0, 0, 0, 40, 1, 50, 0, 60, 0]);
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
