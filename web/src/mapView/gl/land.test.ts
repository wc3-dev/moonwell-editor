import { describe, expect, it, vi } from "vitest";
import { groundRules } from "../../bridge/index.ts";
import { patchTerrain, readTerrain } from "../terrain.ts";
import { terrainBytes } from "../testing.ts";
import { Land } from "./land.ts";
import { anyGl } from "./testing.ts";

/** The numbers each texture was made with, and the rows written since. */
type Made = { values: Float32Array; rows: [number, number][] };

vi.mock("./program.ts", () => ({
  fullScreen: "",
  shaders: () => [],
  floatTexture: (_: unknown, _width: number, _height: number, values: Float32Array): Made => ({
    values: values.slice(),
    rows: [],
  }),
  floatRows: (
    _: unknown,
    texture: Made,
    width: number,
    { from, to }: { from: number; to: number },
    values: Float32Array,
    channels: number,
  ) => {
    const [start, end] = [from * width * channels, (to + 1) * width * channels];
    texture.values.set(values.subarray(start, end), start);
    texture.rows.push([from, to]);
  },
  maskTexture: (_: unknown, _width: number, _height: number, cells: Uint8Array) => ({ cells }),
  program: () => ({}),
}));

const flat = () =>
  readTerrain(
    terrainBytes(9, 9, () => 0),
    0,
    0,
  );
const made = (land: Land) => land.textures as unknown as Record<keyof Land["textures"], Made>;

describe("Land.patch", () => {
  it("leaves on the card what a terrain with the change would have put there, by writing its rows only", () => {
    const terrain = flat();
    const land = new Land(anyGl().gl, terrain, false);
    const { dark } = land;
    const hill = terrainBytes(
      3,
      3,
      (corner) => corner * 20,
      () => 50,
      [3, 4],
    );
    land.patch(patchTerrain(terrain, hill));
    expect(made(land).slopes.rows).toEqual([[3, 7]]);

    const whole = new Land(anyGl().gl, terrain, false);
    for (const sheet of ["heights", "relief", "slopes", "surface"] as const)
      expect(made(land)[sheet].values).toEqual(made(whole)[sheet].values);
    expect([land.reach, land.lowest]).toEqual([whole.reach, whole.lowest]);
    // The shadow in the patch's first tile is another one.
    expect(land.dark).not.toBe(dark);
  });

  it("makes the dark anew only where that is another", () => {
    const terrain = flat();
    const land = new Land(anyGl().gl, terrain, false);
    const hill = terrainBytes(2, 2, () => 20);
    land.patch(patchTerrain(terrain, hill));
    const { dark } = land;
    land.patch(
      patchTerrain(
        terrain,
        terrainBytes(2, 2, () => 40),
      ),
    );
    expect(land.dark).toBe(dark);
    const bytes = terrainBytes(2, 2, () => 40);
    new Uint8Array(bytes)[16 + 4 * 12 + 8] = groundRules.drawn | groundRules.outside;
    land.patch(patchTerrain(terrain, bytes));
    expect(land.dark).not.toBe(dark);
  });
});
