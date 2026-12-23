/**
 * The map view's scene as the app sends it (the mapScene command, MoonwellEditor.Map's MapSceneView, its types generated
 * into bridge.gen.ts) and the terrain's bytes (the asset host's /terrain, TerrainBytes): corners every 128, row by row
 * from the bottom left.
 */

export type {
  CameraMark,
  CliffPiece,
  MapSceneView,
  PlacedThing,
  RegionMark,
  SceneLight,
  SceneLights,
  TerrainTexture,
  ThingKind,
  UnitShadow,
  WaterLook,
} from "../bridge.gen.ts";

/**
 * The terrain's corners and tiles: the ground's height, the height without cliff levels (`relief`, what a cliff model
 * stands on), the water's surface (NaN for none); a tile's four layers as texture, piece pairs (255 for none) and its
 * flags (bit 0 the ground is drawn, bit 1 outside the playable area, bit 2 boundary); and a quarter tile's baked
 * Classic shadow (war3map.shd, 255 in shadow), four by four a tile.
 */
export type Terrain = {
  columns: number;
  rows: number;
  left: number;
  bottom: number;
  ground: Float32Array;
  relief: Float32Array;
  water: Float32Array;
  layers: Uint8Array;
  tiles: Uint8Array;
  shadows: Uint8Array;
};

/** Reads the terrain bytes; `left` and `bottom` come from the scene. Throws when the bytes are not of their size. */
export function readTerrain(buffer: ArrayBuffer, left: number, bottom: number): Terrain {
  if (buffer.byteLength < 8) throw new Error("The terrain is cut short.");
  const head = new DataView(buffer);
  const columns = head.getInt32(0, true);
  const rows = head.getInt32(4, true);
  const corners = columns * rows;
  const tiles = Math.max(columns - 1, 0) * Math.max(rows - 1, 0);
  if (columns < 0 || rows < 0 || buffer.byteLength !== 8 + corners * 12 + tiles * 25) {
    throw new Error("The terrain is not of its size.");
  }
  // Float32Array reads the machine's order, which is little-endian on every machine WebView2 runs on.
  return {
    columns,
    rows,
    left,
    bottom,
    ground: new Float32Array(buffer, 8, corners),
    relief: new Float32Array(buffer, 8 + corners * 4, corners),
    water: new Float32Array(buffer, 8 + corners * 8, corners),
    layers: new Uint8Array(buffer, 8 + corners * 12, tiles * 8),
    tiles: new Uint8Array(buffer, 8 + corners * 12 + tiles * 8, tiles),
    shadows: new Uint8Array(buffer, 8 + corners * 12 + tiles * 9, tiles * 16),
  };
}

/**
 * Writes a terrain edit's patch (TerrainBytes.Patch: int32 left, bottom, columns and rows of corners; their ground,
 * relief and water; then the tiles between them, four layers each, then their flags) over `terrain`. Throws when the
 * bytes are not of their size or the corners are not the terrain's.
 */
export function patchTerrain(terrain: Terrain, buffer: ArrayBuffer): void {
  if (buffer.byteLength < 16) throw new Error("The terrain patch is cut short.");
  const head = new DataView(buffer);
  const left = head.getInt32(0, true);
  const bottom = head.getInt32(4, true);
  const columns = head.getInt32(8, true);
  const rows = head.getInt32(12, true);
  const corners = columns * rows;
  const tiles = Math.max(columns - 1, 0) * Math.max(rows - 1, 0);
  if (
    left < 0 ||
    bottom < 0 ||
    columns < 1 ||
    rows < 1 ||
    left + columns > terrain.columns ||
    bottom + rows > terrain.rows ||
    buffer.byteLength !== 16 + corners * 12 + tiles * 9
  ) {
    throw new Error("The terrain patch is not of its size.");
  }
  const ground = new Float32Array(buffer, 16, corners);
  const relief = new Float32Array(buffer, 16 + corners * 4, corners);
  const water = new Float32Array(buffer, 16 + corners * 8, corners);
  const layers = new Uint8Array(buffer, 16 + corners * 12, tiles * 8);
  const flags = new Uint8Array(buffer, 16 + corners * 12 + tiles * 8, tiles);
  for (let row = 0; row < rows; row++) {
    const to = (bottom + row) * terrain.columns + left;
    terrain.ground.set(ground.subarray(row * columns, (row + 1) * columns), to);
    terrain.relief.set(relief.subarray(row * columns, (row + 1) * columns), to);
    terrain.water.set(water.subarray(row * columns, (row + 1) * columns), to);
  }
  const across = columns - 1;
  for (let row = 0; row < rows - 1; row++) {
    const to = ((bottom + row) * (terrain.columns - 1) + left) * 8;
    terrain.layers.set(layers.subarray(row * across * 8, (row + 1) * across * 8), to);
    terrain.tiles.set(flags.subarray(row * across, (row + 1) * across), to / 8);
  }
}

/**
 * How the ground is lit at every corner, two numbers each: the fall over the two tiles to its left and right, and over
 * the two below and above it. The ground's own height always counts; a cliff level's step only along an edge where a
 * tile is drawn as ground, which is a ramp's. So the ground by a cliff is lit as if the cliff were not there, as the
 * game lights it (seen in 3.0.1, Classic graphics).
 */
export function slopes(terrain: Terrain): Float32Array {
  const { columns, rows, ground, relief, tiles } = terrain;
  const across = columns - 1;
  const falls = new Float32Array(columns * rows * 2);
  const drawn = (column: number, row: number) =>
    column >= 0 &&
    row >= 0 &&
    column < across &&
    row < rows - 1 &&
    ((tiles[row * across + column] ?? 0) & 1) === 1;
  const fall = (from: number, to: number, stepped: boolean) => {
    const heights = stepped ? ground : relief;
    return (heights[from] ?? 0) - (heights[to] ?? 0);
  };
  for (let row = 0; row < rows; row++) {
    for (let column = 0; column < columns; column++) {
      const at = row * columns + column;
      if (column < across) {
        const step = fall(at, at + 1, drawn(column, row) || drawn(column, row - 1));
        falls[at * 2] = (falls[at * 2] ?? 0) + step;
        falls[at * 2 + 2] = (falls[at * 2 + 2] ?? 0) + step;
      }
      if (row < rows - 1) {
        const step = fall(at, at + columns, drawn(column, row) || drawn(column - 1, row));
        falls[at * 2 + 1] = (falls[at * 2 + 1] ?? 0) + step;
        falls[(at + columns) * 2 + 1] = (falls[(at + columns) * 2 + 1] ?? 0) + step;
      }
    }
  }
  return falls;
}

/** The height of what is seen from above at a point: the ground, or the water over it at the nearest corner. */
export function surfaceAt(terrain: Terrain, x: number, y: number): number {
  const ground = groundAt(terrain, x, y);
  const column = Math.round((x - terrain.left) / 128);
  const row = Math.round((y - terrain.bottom) / 128);
  // NaN, no water, leaves the ground.
  const water = terrain.water[row * terrain.columns + column] ?? Number.NaN;
  return Number.isNaN(water) ? ground : Math.max(water, ground);
}

/**
 * The ground's height at a point: the bilinear blend of its tile's four corners, as the game's GetLocationZ blends
 * them (docs/game-facts.md, 10-28). A point outside the grid reads its edge.
 */
export function groundAt(terrain: Terrain, x: number, y: number): number {
  const { columns, rows, ground } = terrain;
  if (columns === 0 || rows === 0) return 0;
  const u = Math.min(Math.max((x - terrain.left) / 128, 0), columns - 1);
  const v = Math.min(Math.max((y - terrain.bottom) / 128, 0), rows - 1);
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
