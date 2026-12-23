/**
 * The foam along the shore: the tiles that get one of the tileset's shoreline models and which way it turns, and what the
 * models' particle emitters say. The models are nothing but emitters (`Shoreline`, `ShorelineInsideCorner` and
 * `ShorelineOutsideCorner`, named by TerrainArt\Water.slk).
 */
import { groundRules } from "../bridge/index.ts";
import type { Terrain } from "./terrain.ts";

/** Where the shore runs through a tile: straight across, round one deep corner, or round one corner of land. */
export type ShoreKind = "straight" | "inside" | "outside";

/** One shoreline model: the middle of its tile, its height, and its quarter turns to the left. */
export type ShorePiece = { kind: ShoreKind; x: number; y: number; z: number; turns: number };

const { tileSize, foam } = groundRules;

/**
 * Each model by the tile's deep corners (1 bottom left, 2 bottom right, 4 top left, 8 top right). Unturned, the straight
 * one has its water to the right, the inside corner its one deep corner at the top left, and the outside corner its one
 * corner of land there. A tile with two deep corners across from each other gets none; the game is not checked for it.
 */
const pieces: Record<number, [ShoreKind, number]> = {
  10: ["straight", 0],
  12: ["straight", 1],
  5: ["straight", 2],
  3: ["straight", 3],
  4: ["inside", 0],
  1: ["inside", 1],
  2: ["inside", 2],
  8: ["inside", 3],
  11: ["outside", 0],
  14: ["outside", 1],
  13: ["outside", 2],
  7: ["outside", 3],
};

/** The shoreline models of a terrain, each at the height of the water at its tile's top-right corner. */
export function shorePieces(terrain: Terrain): ShorePiece[] {
  const across = terrain.columns - 1;
  const found: ShorePiece[] = [];
  for (const [tile, flags] of terrain.tiles.entries()) {
    const piece = pieces[Math.floor(flags / foam)];
    if (!piece) continue;
    const column = tile % across;
    const row = Math.floor(tile / across);
    const z = terrain.water[(row + 1) * terrain.columns + column + 1] ?? 0;
    found.push({
      kind: piece[0],
      x: terrain.left + (column + 0.5) * tileSize,
      y: terrain.bottom + (row + 0.5) * tileSize,
      z,
      turns: piece[1],
    });
  }
  return found;
}

/** An emitter of flat particles that keep their size, colour and way from birth to death by their age. */
export type FoamEmitter = {
  texture: string;
  /** Where it stands in its model, and the way its particles go, a unit vector; `side` is the line they start on. */
  pivot: [number, number, number];
  toward: [number, number, number];
  side: [number, number, number];
  /** How long that line is. */
  length: number;
  speed: number;
  /** How much a particle's speed differs, as a part of it, and how far its way strays, in radians. */
  variation: number;
  latitude: number;
  life: number;
  /** Particles a second. */
  rate: number;
  /** The part of its life at which a particle is as the middle of the three says. */
  middle: number;
  /** Red, green, blue and alpha at birth, in the middle and at death, and half the particle's width at each. */
  colors: number[];
  sizes: [number, number, number];
};

type Emitter2 = {
  Flags?: number;
  FilterMode?: number;
  TextureID?: number;
  Rotation?: { Keys?: { Vector: ArrayLike<number> }[] };
  PivotPoint?: ArrayLike<number>;
  Visibility?: unknown;
  SegmentColor?: ArrayLike<number>[];
  Alpha?: ArrayLike<number>;
  ParticleScaling?: ArrayLike<number>;
  [name: string]: unknown;
};

/** How many of the particles an emitter's model asks for the game gives off (measured in 3.0.1, Particles at High). */
const given = 0.9;

/** The flag of an emitter whose particles lie flat on the ground. */
const flat = 0x100000;

/** `vector` turned by the quaternion `q`. */
function turned(vector: [number, number, number], q: ArrayLike<number>): [number, number, number] {
  const [x, y, z, w] = [q[0] ?? 0, q[1] ?? 0, q[2] ?? 0, q[3] ?? 1];
  const [a, b, c] = vector;
  const [i, j, k] = [2 * (y * c - z * b), 2 * (z * a - x * c), 2 * (x * b - y * a)];
  return [a + w * i + y * k - z * j, b + w * j + z * i - x * k, c + w * k + x * j - y * i];
}

/**
 * The flat, additive emitters of a parsed model. The straight shoreline's other emitter, a splash of upright particles
 * its rare second animation plays, is left out.
 */
export function foamEmitters(model: {
  ParticleEmitters2?: unknown;
  Textures?: unknown;
}): FoamEmitter[] {
  const textures = (model.Textures ?? []) as { Image?: string }[];
  const number = (value: unknown) => (typeof value === "number" ? value : 0);
  return ((model.ParticleEmitters2 ?? []) as Emitter2[])
    .filter((emitter) => ((emitter.Flags ?? 0) & flat) !== 0 && emitter.FilterMode === 1)
    .map((emitter) => {
      const rotation = emitter.Rotation?.Keys?.[0]?.Vector ?? [0, 0, 0, 1];
      const { SegmentColor: color = [], Alpha: alpha = [], ParticleScaling: size = [] } = emitter;
      const pivot = emitter.PivotPoint ?? [];
      return {
        texture: textures[emitter.TextureID ?? 0]?.Image ?? "",
        pivot: [pivot[0] ?? 0, pivot[1] ?? 0, pivot[2] ?? 0],
        toward: turned([0, 0, 1], rotation),
        side: turned([0, 1, 0], rotation),
        length: number(emitter.Length),
        speed: number(emitter.Speed),
        variation: number(emitter.Variation),
        latitude: (number(emitter.Latitude) * Math.PI) / 180,
        life: number(emitter.LifeSpan),
        rate: number(emitter.EmissionRate) * given,
        middle: number(emitter.Time),
        colors: [0, 1, 2].flatMap((at) => [
          ...[0, 1, 2].map((channel) => color[at]?.[channel] ?? 1),
          (alpha[at] ?? 255) / 255,
        ]),
        sizes: [size[0] ?? 0, size[1] ?? 0, size[2] ?? 0],
      } satisfies FoamEmitter;
    });
}
