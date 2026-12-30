import { describe, expect, it } from "vitest";
import { readTerrain, slopes } from "../terrain.ts";
import { terrainBytes } from "../testing.ts";
import { instanceFloats } from "./batches.ts";
import { type CliffCopies, cliffNormals, hardEdged } from "./cliffNormals.ts";

// Copies of a one-tile model standing at each of `places`, not turned.
function copies(places: [number, number][], positions: number[], normals: number[]): CliffCopies {
  const instances = new Float32Array(places.length * instanceFloats);
  places.forEach(([x, y], copy) => {
    instances.set([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, x, y, 0, 1], copy * instanceFloats);
  });
  return {
    instances,
    copies: [...places.keys()],
    hard: false,
    geosets: [{ positions: Float32Array.from(positions), normals: Float32Array.from(normals) }],
  };
}

describe("cliffNormals", () => {
  const terrain = readTerrain(
    terrainBytes(3, 2, () => 0),
    1000,
    0,
  );
  terrain.relief.set([0, 64, 128, 0, 64, 128]);
  terrain.ground.set(terrain.relief);
  const falls = slopes(terrain);

  it("lights a grid corner as the ground, a shared edge by both cliffs' mean, the inside as the model", () => {
    const [left] = cliffNormals(
      [
        copies([[1000, 0]], [128, 0, 9, 128, 64, 30, 64, 64, 30], [1, 0, 0, 0, 0, 1, 0, 1, 0]),
        copies([[1128, 0]], [0, 64, 30, 0, 64, 90], [1, 0, 0, 0, -1, 0]),
      ],
      terrain,
      falls,
    );
    const normals = Array.from(left?.[0] ?? []);
    // The ground rises 128 over the two tiles beside the middle corner.
    expect(normals.slice(0, 3)).toEqual([-0.5, 0, 1]);
    expect(normals.slice(3, 6)).toEqual([1, 0, 1]);
    expect(normals.slice(6, 9)).toEqual([0, 1, 0]);
  });

  it("keeps an edge's normal where no other cliff has a vertex, as high up a wall", () => {
    const [, right] = cliffNormals(
      [
        copies([[1000, 0]], [128, 64, 30], [0, 0, 1]),
        copies([[1128, 0]], [0, 64, 30, 0, 64, 90], [1, 0, 0, 0, -1, 0]),
      ],
      terrain,
      falls,
    );
    expect(Array.from(right?.[0] ?? []).slice(3, 6)).toEqual([0, -1, 0]);
  });

  it("keeps a hard-edged cliff's normals but at the grid's corners", () => {
    const city = copies([[1000, 0]], [128, 0, 9, 128, 64, 30], [1, 0, 0, 0, 0, 1]);
    const [left] = cliffNormals(
      [
        { ...city, hard: true },
        { ...copies([[1128, 0]], [0, 64, 30], [1, 0, 0]), hard: true },
      ],
      terrain,
      falls,
    );
    expect(Array.from(left?.[0] ?? [])).toEqual([-0.5, 0, 1, 0, 0, 1]);
  });

  it("finds the city's models by their folder", () => {
    const models =
      "Doodads\\Terrain\\CityCliffs\\CityCliffsAAAB0.mdx doodads/terrain/citycliffTrans/x.mdx";
    expect(models.split(" ").map(hardEdged)).toEqual([true, true]);
    expect(hardEdged("Doodads\\Terrain\\Cliffs\\CliffsAAAB0.mdx")).toBe(false);
  });
});
