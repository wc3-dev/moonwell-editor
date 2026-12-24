import { describe, expect, it } from "vitest";
import { groundRules } from "../../bridge/index.ts";
import { readTerrain } from "../terrain.ts";
import { terrainBytes } from "../testing.ts";
import { Corners } from "./flat.ts";
import { addLoop, addRing } from "./marks.ts";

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
      terrain,
      [
        [0, 0],
        [512, 0],
      ],
      [1, 0, 0],
    );
    const places = placesOf(corners);
    expect(places).toHaveLength((512 / 32) * 2 * 2);
    expect([places[0], places.at(-1)]).toEqual([
      [0, 0, 106],
      [0, 0, 106],
    ]);
    expect(places).toContainEqual([384, 0, 390]);
    for (const [index, place] of places.entries())
      if (index % 2 === 0 && index > 0) expect(place).toEqual(places[index - 1]);
    expect(corners.numbers.slice(3, 6)).toEqual([1, 0, 0]);
  });
});

describe("addRing", () => {
  it("goes round a point in a band on the ground, wider for a wider ring", () => {
    const widthOf = (radius: number) => {
      const corners = new Corners();
      addRing(corners, terrain, { x: 300, y: 300, radius });
      const far = placesOf(corners).map(([x = 0, y = 0]) => Math.hypot(x - 300, y - 300));
      expect(Math.max(...far)).toBeCloseTo(radius);
      return Math.max(...far) - Math.min(...far);
    };
    expect(widthOf(28)).toBeCloseTo(4);
    expect(widthOf(200)).toBeCloseTo(14);
  });
});
