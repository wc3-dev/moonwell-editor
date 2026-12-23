/**
 * The ground's corners and tiles as the view draws them, read from the core's bytes (`/terrain/ground`), which
 * `groundRules` lays out: corners every 128, row by row from the bottom left.
 */
import { groundRules, type MapRect } from "../bridge/index.ts";

const { tileSize, layers, quartersAcross, drawn, rampGround } = groundRules;

/** Bytes before the first corner, those a corner has and those a tile has. */
const head = 8;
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

/** Reads the core's bytes; `left` and `bottom` come from the scene. Throws when they are not of their size. */
export function readTerrain(buffer: ArrayBuffer, left: number, bottom: number): Terrain {
  if (buffer.byteLength < head) throw new Error("The terrain is cut short.");
  const size = new DataView(buffer);
  const columns = size.getInt32(0, true);
  const rows = size.getInt32(4, true);
  const corners = columns * rows;
  const tiles = Math.max(columns - 1, 0) * Math.max(rows - 1, 0);
  if (columns < 0 || rows < 0 || buffer.byteLength !== head + corners * ofCorner + tiles * ofTile) {
    throw new Error("The terrain is not of its size.");
  }
  // Float32Array reads the machine's order, which is little-endian on every machine WebView2 runs on.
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
 * How the ground is lit at every corner, two numbers each: the fall over the two tiles to its left and right, and over
 * the two below and above it. The ground's own height always counts; a cliff level's step only along an edge where a
 * tile is drawn as ground, so the ground by a cliff is lit as if the cliff were not there. Along the edges of a ramp's
 * tiles the ground's own height counts once more than the ramp's slope, as the game has it (seen in 3.0.1, Classic
 * graphics, on made-up ramps and four of the install's maps).
 */
export function slopes(terrain: Terrain): Float32Array {
  const { columns, rows, ground, relief, tiles } = terrain;
  const across = columns - 1;
  const falls = new Float32Array(columns * rows * 2);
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
  for (let row = 0; row < rows; row++) {
    for (let column = 0; column < columns; column++) {
      const at = row * columns + column;
      if (column < across) {
        const step = fall(at, at + 1, flagsOf(column, row) | flagsOf(column, row - 1));
        falls[at * 2] = (falls[at * 2] ?? 0) + step;
        falls[at * 2 + 2] = (falls[at * 2 + 2] ?? 0) + step;
      }
      if (row < rows - 1) {
        const step = fall(at, at + columns, flagsOf(column, row) | flagsOf(column - 1, row));
        falls[at * 2 + 1] = (falls[at * 2 + 1] ?? 0) + step;
        falls[(at + columns) * 2 + 1] = (falls[(at + columns) * 2 + 1] ?? 0) + step;
      }
    }
  }
  return falls;
}

/**
 * The ground's height at a point: the blend of its tile's four corners, as the game's GetLocationZ blends
 * them (seen in the game, 2026-10-28). A point outside the grid reads its edge.
 */
export function groundAt(terrain: Terrain, x: number, y: number): number {
  const { columns, rows, ground } = terrain;
  if (columns === 0 || rows === 0) return 0;
  const u = Math.min(Math.max((x - terrain.left) / tileSize, 0), columns - 1);
  const v = Math.min(Math.max((y - terrain.bottom) / tileSize, 0), rows - 1);
  const i = Math.min(Math.floor(u), Math.max(columns - 2, 0));
  const j = Math.min(Math.floor(v), Math.max(rows - 2, 0));
  const right = Math.min(i + 1, columns - 1);
  const top = Math.min(j + 1, rows - 1);
  const fx = u - i;
  const fy = v - j;
  const at = (column: number, row: number) => ground[row * columns + column] ?? 0;
  return (
    (1 - fy) * ((1 - fx) * at(i, j) + fx * at(right, j)) +
    fy * ((1 - fx) * at(i, top) + fx * at(right, top))
  );
}

/** The map's edges: its outermost corners. */
export function edgesOf({ left, bottom, columns, rows }: Terrain): MapRect {
  const side = (corners: number) => Math.max(corners - 1, 0) * tileSize;
  return { left, bottom, right: left + side(columns), top: bottom + side(rows) };
}
