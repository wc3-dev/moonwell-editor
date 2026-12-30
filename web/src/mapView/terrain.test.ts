import { describe, expect, it } from "vitest";
import { bytes, connect, groundRules, part, thingsOf } from "../bridge/index.ts";
import { lookAtAMap } from "../bridge/testing.ts";
import {
  drawnAt,
  groundAt,
  patchTerrain,
  readTerrain,
  slopes,
  surfaceAt,
  waterAt,
  wholeOf,
} from "./terrain.ts";
import { terrainBytes } from "./testing.ts";

describe("readTerrain", () => {
  it("reads each array at its place", () => {
    const terrain = readTerrain(
      terrainBytes(
        3,
        2,
        (i) => i,
        (i) => (i === 0 ? -89.6 : Number.NaN),
      ),
      -128,
      64,
    );

    expect([terrain.columns, terrain.rows, terrain.left, terrain.bottom]).toEqual([3, 2, -128, 64]);
    expect(Array.from(terrain.ground)).toEqual([0, 1, 2, 3, 4, 5]);
    expect(terrain.relief[4]).toBe(2);
    expect(terrain.water[0]).toBeCloseTo(-89.6, 3);
    expect(Number.isNaN(terrain.water[1])).toBe(true);
    expect(Array.from(terrain.layers.subarray(0, 4))).toEqual([3, 19, 255, 255]);
    expect(Array.from(terrain.tiles)).toEqual([1, 1]);
    expect(terrain.shadows.length).toBe(2 * 16);
    expect(terrain.shadows[0]).toBe(255);
    expect(terrain.shadows[1]).toBe(0);
  });

  it("refuses bytes of another size", () => {
    expect(readTerrain(new ArrayBuffer(0), 0, 0)).toMatchObject({ columns: 0, rows: 0 });
    expect(() => readTerrain(new ArrayBuffer(12), 0, 0)).toThrow();
    expect(() => readTerrain(terrainBytes(3, 2, () => 0).slice(0, -1), 0, 0)).toThrow();
  });
});

describe("patchTerrain", () => {
  /** Six by five corners, each as high as its number. */
  const bytes = (change: (corner: number) => number) => terrainBytes(6, 5, change);
  const terrain = () =>
    readTerrain(
      bytes((corner) => corner),
      0,
      0,
    );

  it("writes the corners, and what the tiles between them have, where they are", () => {
    const now = terrain();
    const patch = terrainBytes(
      3,
      2,
      (corner) => 100 + corner,
      () => 7,
      [2, 3],
    );
    expect(patchTerrain(now, patch)).toEqual({
      area: { left: 2, bottom: 3, right: 4, top: 4 },
      tiles: true,
      dark: true,
    });
    const row = (numbers: ArrayLike<number>, wide: number, at: number) =>
      Array.from(numbers).slice(wide * at, wide * (at + 1));
    expect(row(now.ground, 6, 2)).toEqual([12, 13, 14, 15, 16, 17]);
    expect(row(now.ground, 6, 3)).toEqual([18, 19, 100, 101, 102, 23]);
    expect(row(now.ground, 6, 4)).toEqual([24, 25, 103, 104, 105, 29]);
    expect(row(now.relief, 6, 3)).toEqual([9, 9.5, 50, 50.5, 51, 11.5]);
    expect(row(now.water, 6, 4)).toEqual([Number.NaN, Number.NaN, 7, 7, 7, Number.NaN]);
    // The patch's first tile has layers and a shadow; the map's own first tile has them too.
    expect(row(now.layers, 5 * 8, 3).slice(16, 20)).toEqual([3, 19, 255, 255]);
    expect(row(now.shadows, 5 * 4, 3 * 4)).toEqual([
      ...Array(8).fill(0),
      255,
      ...Array(11).fill(0),
    ]);
    expect(now.shadows.reduce((sum, each) => sum + Number(each > 0), 0)).toBe(2);
  });

  it("says when no tile is drawn another way, and none lies in other dark", () => {
    const now = terrain();
    const patch = (tile = 1) => {
      const made = terrainBytes(2, 2, () => 9);
      new Uint8Array(made)[16 + 4 * 12 + 8] = tile;
      return made;
    };
    expect(patchTerrain(now, patch())).toMatchObject({ tiles: false, dark: false });
    expect(patchTerrain(now, patch(1 | 4))).toMatchObject({ tiles: true, dark: false });
    expect(patchTerrain(now, patch(1 | 4 | 2))).toMatchObject({ tiles: true, dark: true });
  });

  it("refuses one of another map", () => {
    const outside = terrainBytes(
      3,
      3,
      () => 0,
      () => 0,
      [4, 0],
    );
    expect(() => patchTerrain(terrain(), outside)).toThrow();
  });
});

describe("slopes", () => {
  // Three by three corners, the right column a cliff level up; the ground's own height rises 10 a column.
  function cliff(drawn: number[]) {
    const terrain = readTerrain(
      terrainBytes(3, 3, () => 0),
      0,
      0,
    );
    for (let i = 0; i < 9; i++) {
      terrain.relief[i] = (i % 3) * 10;
      terrain.ground[i] = (i % 3) * 10 + (i % 3 === 2 ? 128 : 0);
    }
    terrain.tiles.set(drawn);
    return Array.from(slopes(terrain));
  }

  it("leaves a cliff's step out and keeps the ground's own height", () => {
    const falls = cliff([1, 0, 1, 0]);
    expect(falls.slice(3 * 2, 6 * 2)).toEqual([-10, 0, -20, 0, -10, 0]);
  });

  it("counts the step along a tile drawn as ground, a ramp's", () => {
    const falls = cliff([1, 0, 1, 1]);
    expect(falls.slice(0, 3 * 2)).toEqual([-10, 0, -20, 0, -10, 0]);
    expect(falls.slice(3 * 2, 6 * 2)).toEqual([-10, 0, -148, 0, -138, 0]);
  });

  it("counts the ground's own height once more along a ramp's tile", () => {
    const falls = cliff([1, 0, 1, 1 | 4]);
    expect(falls.slice(0, 3 * 2)).toEqual([-10, 0, -20, 0, -10, 0]);
    expect(falls.slice(3 * 2, 6 * 2)).toEqual([-10, 0, -158, 0, -148, 0]);
  });

  it("works out some corners as it does all", () => {
    const terrain = readTerrain(
      terrainBytes(6, 6, (i) => (i * 37) % 50),
      0,
      0,
    );
    const falls = new Float32Array(72);
    slopes(terrain, { left: 0, bottom: 0, right: 2, top: 5 }, falls);
    slopes(terrain, { left: 3, bottom: 0, right: 5, top: 5 }, falls);
    expect(falls).toEqual(slopes(terrain, wholeOf(terrain)));
  });

  it("falls along the rows as along the columns", () => {
    const terrain = readTerrain(
      terrainBytes(2, 3, (i) => Math.floor(i / 2) * 30),
      0,
      0,
    );
    expect(Array.from(slopes(terrain))).toEqual([0, -30, 0, -30, 0, -60, 0, -60, 0, -30, 0, -30]);
  });
});

describe("groundAt", () => {
  // The C# test's case: a tile whose right corners are 128 up.
  const terrain = readTerrain(
    terrainBytes(2, 2, (i) => (i % 2) * 128),
    0,
    0,
  );

  it("blends the four corners", () => {
    expect(groundAt(terrain, 64, 64)).toBeCloseTo(64, 3);
    expect(groundAt(terrain, 32, 100)).toBeCloseTo(32, 3);
  });

  it("is the water's surface where that is higher", () => {
    const lake = readTerrain(
      terrainBytes(
        2,
        2,
        (i) => (i % 2) * 128,
        () => 50,
      ),
      0,
      0,
    );
    expect([surfaceAt(lake, 0, 0), surfaceAt(lake, 128, 0)]).toEqual([50, 128]);
    expect(surfaceAt(terrain, 0, 0)).toBe(0);
  });

  it("has water over a tile that is wet, as high as its corners say, but none under the ground", () => {
    // The ground climbs from -100 to 100 over two tiles, and the water from 0 to 20 over the first, which is the only wet one.
    const shore = readTerrain(
      terrainBytes(
        3,
        2,
        (i) => (i % 3) * 100 - 100,
        (i) => (i % 3) * 20,
      ),
      0,
      0,
    );
    shore.tiles.set([groundRules.drawn | groundRules.wet, groundRules.drawn]);
    expect([waterAt(shore, 64, 64), waterAt(shore, -10, 0)]).toEqual([10, 0]);
    // Past where the ground comes out of it, and on the dry tile.
    expect([waterAt(shore, 127, 0), waterAt(shore, 192, 0)]).toEqual([
      expect.closeTo(19.8, 1),
      null,
    ]);
    shore.ground.fill(15);
    expect(waterAt(shore, 64, 64)).toBeNull();
  });

  it("reads the edge outside the grid", () => {
    expect(groundAt(terrain, 500, 500)).toBeCloseTo(128, 3);
    expect(groundAt(terrain, -500, 0)).toBeCloseTo(0, 3);
  });

  it("gives the heights the core stands units at", async () => {
    const core = lookAtAMap();
    connect(core);
    await part("map").open({ path: "C:\\Maps\\Sample", discard: false });
    const { scene, things } = part("terrain");
    const { left, bottom, ground } = await scene({ mode: "de" });
    const terrain = readTerrain(await bytes("terrain", "ground", { number: ground }), left, bottom);
    const all = thingsOf(await things({ mode: "de" }));
    const footmen = all.filter(({ typeId }) => typeId === "hfoo");

    expect(footmen).toHaveLength(16);
    for (const { x, y, z } of footmen) expect(groundAt(terrain, x, y)).toBeCloseTo(z, 2);
  });
});

describe("drawnAt", () => {
  it("is on the two triangles that a tile is drawn as, and as high as the edge off the map", () => {
    // A tile whose lower right and upper left corners are 64 up, between which it is split.
    const terrain = readTerrain(
      terrainBytes(2, 2, (corner) => (corner === 1 || corner === 2 ? 64 : 0)),
      0,
      0,
    );
    expect([0, 32, 64, 96, 128].map((at) => drawnAt(terrain, at, at))).toEqual([0, 32, 64, 32, 0]);
    expect(groundAt(terrain, 64, 64)).toBe(32);
    expect(drawnAt(terrain, 500, -500)).toBe(64);
  });
});
