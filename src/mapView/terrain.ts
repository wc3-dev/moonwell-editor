/**
 * The ground's corners and tiles as the view draws them, read from the core's bytes (`/terrain/ground`, and `ground` of
 * `terrain.changes`), which `groundRules` lays out: corners every 128, row by row from the bottom left.
 */
import { type CornerArea, groundRules, type MapRect } from "../bridge/index.ts";

const { tileSize, layers, quartersAcross, drawn, rampGround, outside, wet } = groundRules;

/** Bytes before the first corner, those a corner has and those a tile has. */
const head = 16;
const ofCorner = 3 * 4;
const ofTile = layers * 2 + 1 + quartersAcross ** 2;

export type Terrain = {
  columns: number;
  rows: number;
  /** Where the first corner is. */
  left: number;
  bottom: number;
  /** Each corner's height. */
  ground: Float32Array;
  /** Its height without cliff levels, which a cliff's model stands on. */
  relief: Float32Array;
  /** The water's surface at the corners of a tile with water, under the ground at a dry one; NaN everywhere else. */
  water: Float32Array;
  /** Each tile's layers, lowest first: a texture's number and its piece, `noLayer` for none. */
  layers: Uint8Array;
  /** Each tile's flags, as `groundRules` names them. */
  tiles: Uint8Array;
  /** The baked Classic shadow of each quarter of a tile's quarter (`war3map.shd`): 255 in shadow. */
  shadows: Uint8Array;
};

/** Some of a terrain, or all of it: `left` and `bottom` are its first corner's column and row. */
function pieceOf(buffer: ArrayBuffer): Terrain {
  if (buffer.byteLength < head) throw new Error("The terrain is cut short.");
  // The typed arrays read the machine's order, which is little-endian on every machine WebView2 runs on.
  const [left = 0, bottom = 0, columns = 0, rows = 0] = new Int32Array(buffer, 0, head / 4);
  const corners = columns * rows;
  const tiles = Math.max(columns - 1, 0) * Math.max(rows - 1, 0);
  if (columns < 0 || rows < 0 || buffer.byteLength !== head + corners * ofCorner + tiles * ofTile) {
    throw new Error("The terrain is not of its size.");
  }
  const floats = (at: number) => new Float32Array(buffer, head + corners * 4 * at, corners);
  const bytes = (at: number, each: number) =>
    new Uint8Array(buffer, head + corners * ofCorner + tiles * at, tiles * each);
  return {
    columns,
    rows,
    left,
    bottom,
    ground: floats(0),
    relief: floats(1),
    water: floats(2),
    layers: bytes(0, layers * 2),
    tiles: bytes(layers * 2, 1),
    shadows: bytes(layers * 2 + 1, quartersAcross ** 2),
  };
}

/**
 * Reads the core's bytes; `left` and `bottom` come from the scene. A map without terrain has none. Throws when they are not of
 * their size.
 */
export function readTerrain(buffer: ArrayBuffer, left: number, bottom: number): Terrain {
  const some = buffer.byteLength > 0 ? buffer : new ArrayBuffer(head);
  return { ...pieceOf(some), left, bottom };
}

/** What a patch changed: its corners, and whether one of its tiles is drawn another way, or lies in other dark. */
export type Patch = { area: CornerArea; tiles: boolean; dark: boolean };

/** Writes the core's bytes of some corners, and of the tiles between them, into a terrain. */
export function patchTerrain(terrain: Terrain, buffer: ArrayBuffer): Patch {
  const piece = pieceOf(buffer);
  const { left, bottom, columns, rows } = piece;
  const area = { left, bottom, right: left + columns - 1, top: bottom + rows - 1 };
  if (left < 0 || bottom < 0 || area.right >= terrain.columns || area.top >= terrain.rows) {
    throw new Error("The change is not of this terrain.");
  }
  const [across, wide] = [Math.max(columns - 1, 0), terrain.columns - 1];
  const corners = { width: columns, wide: terrain.columns, at: bottom * terrain.columns + left };
  const tiles = (each: number) => ({
    width: across * each,
    wide: wide * each,
    at: (bottom * wide + left) * each,
  });
  const quarters = {
    width: across * quartersAcross,
    wide: wide * quartersAcross,
    at: (bottom * quartersAcross * wide + left) * quartersAcross,
  };
  for (const part of ["ground", "relief", "water"] as const) {
    writeRows(piece[part], terrain[part], corners);
  }
  const layered = writeRows(piece.layers, terrain.layers, tiles(layers * 2));
  const flags = writeRows(piece.tiles, terrain.tiles, tiles(1));
  const shaded = writeRows(piece.shadows, terrain.shadows, quarters);
  return { area, tiles: (layered | flags) !== 0, dark: (flags & outside) !== 0 || shaded !== 0 };
}

/** Writes rows of `width` into those of `wide`, from `at` on; gives every bit that is another one than before. */
function writeRows<Numbers extends Float32Array | Uint8Array>(
  from: Numbers,
  to: Numbers,
  { width, wide, at }: { width: number; wide: number; at: number },
): number {
  let changed = 0;
  for (let index = 0; index < from.length; index++) {
    const place = at + Math.floor(index / width) * wide + (index % width);
    const value = from[index] ?? 0;
    changed |= (to[place] ?? 0) ^ value;
    to[place] = value;
  }
  return changed;
}

/** All of a terrain's corners. */
export function wholeOf({ columns, rows }: Pick<Terrain, "columns" | "rows">): CornerArea {
  return { left: 0, bottom: 0, right: columns - 1, top: rows - 1 };
}

/** An area with the corners around it too, as far as the terrain goes. */
export function widened(area: CornerArea, terrain: Pick<Terrain, "columns" | "rows">): CornerArea {
  return {
    left: Math.max(area.left - 1, 0),
    bottom: Math.max(area.bottom - 1, 0),
    right: Math.min(area.right + 1, terrain.columns - 1),
    top: Math.min(area.top + 1, terrain.rows - 1),
  };
}

/**
 * How the ground is lit at every corner, two numbers each: the fall over the two tiles to its left and right, and over
 * the two below and above it. The ground's own height always counts; a cliff level's step only along an edge where a
 * tile is drawn as ground, so the ground by a cliff is lit as if the cliff were not there. Along the edges of a ramp's
 * tiles the ground's own height counts once more than the ramp's slope, as the game has it (seen in 3.0.1, Classic
 * graphics, on made-up ramps and four of the install's maps).
 * @param area Which corners to work out; all of them without it.
 * @param falls Where to write them.
 */
export function slopes(
  terrain: Terrain,
  area = wholeOf(terrain),
  falls: Float32Array = new Float32Array(terrain.columns * terrain.rows * 2),
): Float32Array {
  const { columns, rows, ground, relief, tiles } = terrain;
  const across = columns - 1;
  const flagsOf = (column: number, row: number) =>
    column >= 0 && row >= 0 && column < across && row < rows - 1
      ? (tiles[row * across + column] ?? 0)
      : 0;
  // The fall along an edge, by the flags of the tiles beside it.
  const fall = (from: number, to: number, flags: number) => {
    const own = (relief[from] ?? 0) - (relief[to] ?? 0);
    const whole = (ground[from] ?? 0) - (ground[to] ?? 0);
    return (flags & rampGround) !== 0 ? own + whole : (flags & drawn) !== 0 ? whole : own;
  };
  for (let row = area.bottom; row <= area.top; row++) {
    for (let column = area.left; column <= area.right; column++) {
      const at = row * columns + column;
      const [toLeft, toRight] = [
        flagsOf(column - 1, row) | flagsOf(column - 1, row - 1),
        flagsOf(column, row) | flagsOf(column, row - 1),
      ];
      const [below, over] = [
        flagsOf(column, row - 1) | flagsOf(column - 1, row - 1),
        flagsOf(column, row) | flagsOf(column - 1, row),
      ];
      falls[at * 2] =
        (column > 0 ? fall(at - 1, at, toLeft) : 0) +
        (column < across ? fall(at, at + 1, toRight) : 0);
      falls[at * 2 + 1] =
        (row > 0 ? fall(at - columns, at, below) : 0) +
        (row < rows - 1 ? fall(at, at + columns, over) : 0);
    }
  }
  return falls;
}

/**
 * The ground's height at a point: the blend of its tile's four corners, as the game's GetLocationZ blends
 * them (seen in the game, 2026-10-28). A point outside the grid reads its edge.
 */
export function groundAt(terrain: Terrain, x: number, y: number): number {
  return blended(terrain, terrain.ground, x, y);
}

/** The height of the water's surface at a point; null where there is none, or it is under the ground (TerrainGrid.cs). */
export function waterAt(terrain: Terrain, x: number, y: number): number | null {
  const { columns, rows, left, bottom, tiles, water } = terrain;
  const tile = (at: number, from: number, count: number) =>
    Math.min(Math.max(Math.floor((at - from) / tileSize), 0), count - 2);
  const at = tile(y, bottom, rows) * (columns - 1) + tile(x, left, columns);
  if (((tiles[at] ?? 0) & wet) === 0) return null;
  const surface = blended(terrain, water, x, y);
  return surface > groundAt(terrain, x, y) ? surface : null;
}

function blended(terrain: Terrain, heights: Float32Array, x: number, y: number): number {
  const { columns, rows } = terrain;
  if (columns === 0 || rows === 0) return 0;
  const u = Math.min(Math.max((x - terrain.left) / tileSize, 0), columns - 1);
  const v = Math.min(Math.max((y - terrain.bottom) / tileSize, 0), rows - 1);
  const i = Math.min(Math.floor(u), Math.max(columns - 2, 0));
  const j = Math.min(Math.floor(v), Math.max(rows - 2, 0));
  const right = Math.min(i + 1, columns - 1);
  const top = Math.min(j + 1, rows - 1);
  const fx = u - i;
  const fy = v - j;
  const at = (column: number, row: number) => heights[row * columns + column] ?? 0;
  return (
    (1 - fy) * ((1 - fx) * at(i, j) + fx * at(right, j)) +
    fy * ((1 - fx) * at(i, top) + fx * at(right, top))
  );
}

/** The ground's height at a point, or the water's surface where that is higher. */
export function surfaceAt(terrain: Terrain, x: number, y: number): number {
  const { columns, rows, left, bottom, water } = terrain;
  const nearest = (at: number, from: number, count: number) =>
    Math.min(Math.max(Math.round((at - from) / tileSize), 0), count - 1);
  const level = water[nearest(y, bottom, rows) * columns + nearest(x, left, columns)];
  const ground = groundAt(terrain, x, y);
  return level === undefined || Number.isNaN(level) ? ground : Math.max(ground, level);
}

/** How high what is drawn at a corner is: the ground, or with `water` that over it. One off the map is as the nearest on it. */
export function drawnCorner(terrain: Terrain, column: number, row: number, water = true): number {
  const { columns, rows, ground } = terrain;
  if (columns === 0 || rows === 0) return 0;
  const near = (at: number, count: number) => Math.min(Math.max(at, 0), count - 1);
  const corner = near(row, rows) * columns + near(column, columns);
  const height = ground[corner] ?? 0;
  const level = water ? terrain.water[corner] : undefined;
  return level === undefined || Number.isNaN(level) ? height : Math.max(height, level);
}

/**
 * How high what is drawn is at a point: the ground is two flat triangles a tile, split from its lower right corner to its upper
 * left, which `groundAt`, by which things stand, can lie under. With water it is never lower than the ground or the water.
 */
export function drawnAt(terrain: Terrain, x: number, y: number, water = true): number {
  const [u, v] = [(x - terrain.left) / tileSize, (y - terrain.bottom) / tileSize];
  const [column, row] = [Math.floor(u), Math.floor(v)];
  const [across, up] = [u - column, v - row];
  const at = (right: number, above: number) =>
    drawnCorner(terrain, column + right, row + above, water);
  const [lowerRight, upperLeft] = [at(1, 0), at(0, 1)];
  if (across + up <= 1) {
    const corner = at(0, 0);
    return corner + across * (lowerRight - corner) + up * (upperLeft - corner);
  }
  const corner = at(1, 1);
  return corner + (1 - across) * (upperLeft - corner) + (1 - up) * (lowerRight - corner);
}

/** The map's edges: its outermost corners. */
export function edgesOf({ left, bottom, columns, rows }: Terrain): MapRect {
  const side = (corners: number) => Math.max(corners - 1, 0) * tileSize;
  return { left, bottom, right: left + side(columns), top: bottom + side(rows) };
}
