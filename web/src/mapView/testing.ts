/** For the tests of the drawing: terrains and things made by hand. */
import type { PlacedThing } from "../bridge/index.ts";

/**
 * Terrain bytes as the core writes them: columns, rows, ground, relief, water, layers, tiles and baked shadows (the first
 * quarter of a tile's quarter in shadow).
 */
export function terrainBytes(
  columns: number,
  rows: number,
  ground: (index: number) => number,
  water: (index: number) => number = () => Number.NaN,
): ArrayBuffer {
  const corners = columns * rows;
  const tiles = (columns - 1) * (rows - 1);
  const buffer = new ArrayBuffer(8 + corners * 12 + tiles * 25);
  const view = new DataView(buffer);
  view.setInt32(0, columns, true);
  view.setInt32(4, rows, true);
  for (let i = 0; i < corners; i++) {
    view.setFloat32(8 + i * 4, ground(i), true);
    view.setFloat32(8 + corners * 4 + i * 4, ground(i) / 2, true);
    view.setFloat32(8 + corners * 8 + i * 4, water(i), true);
  }
  const layers = new Uint8Array(buffer, 8 + corners * 12, tiles * 8);
  layers.fill(255);
  layers.set([3, 19], 0);
  new Uint8Array(buffer, 8 + corners * 12 + tiles * 8, tiles).fill(1);
  new Uint8Array(buffer, 8 + corners * 12 + tiles * 9, tiles * 16)[0] = 255;
  return buffer;
}

/** A Footman of player 1 in the middle of the map, but for what `change` says. */
export function footman(change: Partial<PlacedThing> = {}): PlacedThing {
  return {
    number: 1,
    kind: "unit",
    typeId: "hfoo",
    name: "Footman",
    ref: "gg_unit_hfoo_0001",
    x: 0,
    y: 0,
    z: 0,
    facing: 0,
    scaleX: 1,
    scaleY: 1,
    scaleZ: 1,
    model: "units\\human\\Footman\\Footman.mdl",
    texture: null,
    player: 0,
    owner: 0,
    tint: 0xffffff,
    variation: 0,
    shadow: null,
    dead: false,
    roll: 0,
    pitch: 0,
    animation: "",
    under: null,
    ...change,
  };
}
