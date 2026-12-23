import { describe, expect, it } from "vitest";
import { connect, part } from "../bridge/index.ts";
import { lookAtAMap } from "../bridge/testing.ts";
import { groundAt, readTerrain, slopes } from "./terrain.ts";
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
    expect(() => readTerrain(new ArrayBuffer(12), 0, 0)).toThrow();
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
    const file = await core.fetch(`http://core/terrain/ground?number=${ground}`);
    const terrain = readTerrain(await file.arrayBuffer(), left, bottom);
    const footmen = (await things({ mode: "de" })).filter(({ typeId }) => typeId === "hfoo");

    expect(footmen).toHaveLength(16);
    for (const { x, y, z } of footmen) expect(groundAt(terrain, x, y)).toBeCloseTo(z, 2);
  });
});
