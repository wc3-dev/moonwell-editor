import { describe, expect, it } from "vitest";
import { groundRules } from "../../bridge/index.ts";
import { allLayers } from "../layers.ts";
import { readTerrain } from "../terrain.ts";
import { terrainBytes } from "../testing.ts";
import { Corners } from "./flat.ts";
import { addLoop } from "./marks.ts";

/** A map of 4 by 4 tiles that rises 128 a tile to the right, under water at its two left columns. */
const terrain = readTerrain(
  terrainBytes(
    5,
    5,
    (corner) => (corner % 5) * groundRules.tileSize,
    (corner) => (corner % 5 < 2 ? 100 : Number.NaN),
  ),
  0,
  0,
);

/** The places of the corners, three numbers each. */
const placesOf = ({ numbers }: Corners) =>
  Array.from({ length: numbers.length / 6 }, (_, at) => numbers.slice(at * 6, at * 6 + 3));

describe("addLoop", () => {
  it("follows the ground and the water over it, from each point to the next and back", () => {
    const corners = new Corners();
    addLoop(
      corners,
      { terrain, layers: allLayers },
      [
        [0, 0],
        [512, 0],
      ],
      [1, 0, 0],
    );
    const places = placesOf(corners);
    // It bends at the edges of the tiles alone.
    expect(places).toHaveLength((512 / 128) * 2 * 2);
    expect([places[0], places.at(-1)]).toEqual([
      [0, 0, 106],
      [0, 0, 106],
    ]);
    expect(places).toContainEqual([384, 0, 390]);
    for (const [index, place] of places.entries())
      if (index % 2 === 0 && index > 0) expect(place).toEqual(places[index - 1]);
    expect(corners.numbers.slice(3, 6)).toEqual([1, 0, 0]);
  });

  it("never lies under the ground, which is two triangles a tile", () => {
    // Two by two tiles, flat but for the corner in the middle.
    const hill = readTerrain(
      terrainBytes(3, 3, (corner) => (corner === 4 ? 64 : 0)),
      0,
      0,
    );
    const corners = new Corners();
    const line = [
      [20, 150],
      [120, 240],
    ] as const;
    addLoop(corners, { terrain: hill, layers: allLayers }, line, [1, 1, 1]);
    // The upper left tile is split from its lower right corner, the hill, to its upper left.
    const drawn = (x: number, y: number) => 64 * Math.min(x / 128, 1 - (y - 128) / 128);
    const places = placesOf(corners);
    for (let at = 0; at < places.length; at += 2) {
      const [[x = 0, y = 0, z = 0] = [], [toX = 0, toY = 0, toZ = 0] = []] = places.slice(at);
      for (const share of [0, 0.25, 0.5, 0.75, 1]) {
        const ground = drawn(x + (toX - x) * share, y + (toY - y) * share);
        expect(z + (toZ - z) * share).toBeCloseTo(ground + 6);
      }
    }
  });

  it("lies on the bed as it is drawn while the water is hidden", () => {
    // One tile, whose bed goes up to one corner, under water that is level.
    const lake = readTerrain(
      terrainBytes(
        2,
        2,
        (corner) => (corner === 3 ? 64 : 0),
        () => 100,
      ),
      0,
      0,
    );
    const line = [
      [32, 32],
      [96, 96],
    ] as const;
    const heights = (water: boolean) => {
      const corners = new Corners();
      addLoop(corners, { terrain: lake, layers: { ...allLayers, water } }, line, [1, 1, 1]);
      return [...new Set(placesOf(corners).map(([, , z]) => z))];
    };
    expect([heights(true), heights(false)]).toEqual([[106], [6, 38]]);
  });

  it("bends no more often than there is ground, however far out it goes", () => {
    const corners = new Corners();
    const far = 1e9;
    const loop = [
      [-far, -far],
      [far, -far],
      [far, far],
      [-far, far],
    ] as const;
    addLoop(corners, { terrain, layers: allLayers }, loop, [1, 1, 1]);
    expect(placesOf(corners).length).toBeLessThan(200);
  });
});
