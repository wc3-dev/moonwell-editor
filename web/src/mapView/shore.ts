/**
 * The foam along the shore: the tiles that get one of the tileset's shoreline models, and which way it turns. The models are
 * nothing but particle emitters (`Shoreline`, `ShorelineInsideCorner` and `ShorelineOutsideCorner`, named by
 * TerrainArt\Water.slk).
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
 * corner of land there. A tile with two deep corners across from each other gets none (seen in 3.0.1).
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
