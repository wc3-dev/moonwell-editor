import { describe, expect, it } from "vitest";
import { foamEmitters, shorePieces } from "./shore.ts";
import { readTerrain } from "./terrain.ts";
import { terrainBytes } from "./testing.ts";

/** The shore of a terrain of one tile, whose deep corners are `deep` (1 bottom left, 2 right, 4 top left, 8 right). */
function shoreOf(deep: number) {
  const terrain = readTerrain(
    terrainBytes(
      2,
      2,
      () => 0,
      (corner) => 10 * corner,
    ),
    -128,
    256,
  );
  terrain.tiles[0] = 1 | 8 | (deep << 4);
  return shorePieces(terrain);
}

/** Which corner of the tile (as `deep` counts them) an unturned model's corner at the top left lies at after its turns. */
const topLeftTurned = [4, 1, 2, 8];
/** And the two corners at its right. */
const rightTurned = [2 | 8, 4 | 8, 1 | 4, 1 | 2];

describe("shorePieces", () => {
  it("lays nothing where all corners are deep, or none, or two across from each other", () => {
    for (const deep of [0, 15, 6, 9]) expect(shoreOf(deep)).toEqual([]);
  });

  it("stands in the middle of the tile, at its top-right corner's water", () => {
    expect(shoreOf(10)).toEqual([{ kind: "straight", x: -64, y: 320, z: 30, turns: 0 }]);
  });

  it("turns the straight one so its right side is over the deep corners", () => {
    for (const deep of [10, 12, 5, 3]) {
      const [piece] = shoreOf(deep);
      expect(piece?.kind).toBe("straight");
      expect(rightTurned[piece?.turns ?? 0]).toBe(deep);
    }
  });

  it("turns a corner's so its top left is over the odd corner: the deep one inside, the land's outside", () => {
    for (const odd of [1, 2, 4, 8]) {
      const [inside] = shoreOf(odd);
      expect(inside?.kind).toBe("inside");
      expect(topLeftTurned[inside?.turns ?? 0]).toBe(odd);
      const [outside] = shoreOf(15 - odd);
      expect(outside?.kind).toBe("outside");
      expect(topLeftTurned[outside?.turns ?? 0]).toBe(odd);
    }
  });
});

describe("foamEmitters", () => {
  // Shoreline0.mdx's two, as war3-model reads them: the flat one, and the splash of upright particles.
  const foam = {
    Flags: 0x101000,
    FilterMode: 1,
    TextureID: 0,
    Rotation: { Keys: [{ Vector: [0, 0.698, 0, -0.716] }] },
    PivotPoint: [80, 0, 5],
    Speed: 30,
    Variation: 0.5,
    Latitude: 15,
    LifeSpan: 4.5,
    EmissionRate: 0.8,
    Length: 100,
    Time: 0.5,
    SegmentColor: [
      [1, 1, 1],
      [1, 0.5, 1],
      [1, 1, 1],
    ],
    Alpha: [0, 255, 0],
    ParticleScaling: [30, 80, 70],
  };
  const model = {
    Textures: [{ Image: "Textures\\ShorelineParticleXY.blp" }],
    ParticleEmitters2: [foam, { ...foam, Flags: 0x1000 }],
  };

  it("reads the flat emitter, its particles going from the water on the right to the left", () => {
    const emitters = foamEmitters(model);
    expect(emitters).toHaveLength(1);
    const [emitter] = emitters;
    expect(emitter?.texture).toBe("Textures\\ShorelineParticleXY.blp");
    expect(emitter?.toward[0]).toBeCloseTo(-1, 2);
    expect(emitter?.toward[1]).toBeCloseTo(0, 2);
    expect(emitter?.side[1]).toBeCloseTo(1, 2);
    expect(emitter?.latitude).toBeCloseTo(Math.PI / 12);
    expect(emitter?.colors).toEqual([1, 1, 1, 0, 1, 0.5, 1, 1, 1, 1, 1, 0]);
    expect(emitter?.sizes).toEqual([30, 80, 70]);
    expect(emitter?.rate).toBeCloseTo(0.72); // nine in ten of what the model says
  });

  it("gives none for a model without emitters", () => {
    expect(foamEmitters({})).toEqual([]);
  });
});
