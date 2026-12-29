import { mat4 } from "gl-matrix";
import { describe, expect, it, vi } from "vitest";
import type { WaterLook } from "../../bridge/index.ts";
import { wholeOf } from "../terrain.ts";
import type { Land } from "./land.ts";
import type { Target } from "./target.ts";
import { glslFunction, listening, plainLight } from "./testing.ts";
import {
  farFirst,
  surfaceOf,
  tilesOf,
  WaterLayer,
  waterBlocks,
  waterFragment,
  waterFramePaths,
} from "./water.ts";

vi.mock("./program.ts", () => ({
  ...{ fullScreen: "", shaders: () => [], program: () => ({}), plainTexture: () => ({}) },
}));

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

describe("waterBlocks", () => {
  /** A map of `across` by `up` tiles, its bottom left corner at 0, with water on some of its tiles. */
  const lake = (across: number, up: number, isWet: (column: number) => boolean) => ({
    columns: across + 1,
    left: 0,
    bottom: 0,
    tiles: Uint8Array.from({ length: across * up }, (_, tile) => (isWet(tile % across) ? 9 : 1)),
  });

  it("has the tiles drawn by blocks of 4 by 4, row by row or from the farthest from the eye", () => {
    // Six tiles by five: two blocks across, the right one cut off, and two up.
    const blocks = waterBlocks(lake(6, 5, () => true));
    const first = [0, 1, 2, 3, 6, 7, 8, 9, 12, 13, 14, 15, 18, 19, 20, 21];
    const right = [4, 5, 10, 11, 16, 17, 22, 23];
    const above = [24, 25, 26, 27];
    const last = [28, 29];
    const from = (x: number, y: number) => Array.from(tilesOf(farFirst(blocks, x, y)));
    expect(Array.from(tilesOf(blocks))).toEqual([...first, ...right, ...above, ...last]);
    expect(from(0, -500)).toEqual([...last, ...above, ...right, ...first]);
    expect(from(2000, 1200)).toEqual([...first, ...above, ...right, ...last]);
  });

  it("leaves out the dry tiles and the blocks without a wet one", () => {
    const blocks = waterBlocks(lake(12, 1, (column) => column === 1 || column > 9));
    expect(blocks).toEqual([
      { x: 256, y: 256, tiles: [1] },
      { x: 1280, y: 256, tiles: [10, 11] },
    ]);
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

it("has its waves drift by numbers that stay exact however long the page is open", () => {
  const { gl, told } = listening();
  const terrain = { columns: 2, rows: 2, left: 0, bottom: 0, tiles: Uint8Array.of(8) };
  const land = { terrain, textures: {} } as unknown as Land;
  const water = new WaterLayer(gl, land, look, true);
  // Both have gone whole rounds in 2000 seconds.
  for (const time of [10, 600 * 2000 + 10]) {
    water.time = time;
    water.draw(mat4.create(), plainLight, {} as Target);
  }
  const drifts = told.filter(([, uniform]) => uniform === "drift").map((each) => each.slice(2));
  const drift = [expect.closeTo(0.035, 6), expect.closeTo(0.3, 6)];
  expect(drifts).toEqual([drift, drift]);
});
