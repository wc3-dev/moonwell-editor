/**
 * The dark the game lays over the ground and cliffs: the tiles outside the playable area and those with the boundary
 * flag nearly black, and the shadows World Editor baked into the map (war3map.shd, shown in Classic) dark and bluish
 * (measured in 3.0.1 in Classic). Both are the game's fog of war: a surface keeps some of its own colour and goes toward
 * (16, 16, 32), UI\MiscData.txt's [FogOfWar] FoggedTerrain, for the rest.
 * The game keeps it a value a pathing cell, 16 by 16 to every four by four tiles, the cells next to a dark tile dark
 * too, and blends between them; the 16 stretch over their tiles from the first's middle to the last's, so an edge lies
 * up to a cell off, by where in its four tiles it is. Where two such blocks meet, both have the mean of their last cells.
 * A cliff's model takes all its shade from one block, the last cells' going on past the edge (a ramp's side lies over two).
 * Classic's water is darkened by its corners instead (see water.ts).
 * Things in the dark keep as much of their own colour as the ground does, but get none of the fog's, as what blends would add
 * it to what is behind; the particles of the shore were measured so in 3.0.1, and the rest shows as dark (mdlsvensson, 2026-12-25).
 * HD shows no baked shadows, and outside takes the light away, the water's too: all of it, or nearly all in a map whose
 * options have masked areas partially visible. It blends between the cells' middles all over the map, by way of the
 * fog of war's light halfway (measured in 3.0.1 on twelve maps).
 */
import { groundRules, pathingRules } from "../../bridge/index.ts";
import type { Terrain } from "../terrain.ts";

/** The colour the game's fog of war goes toward, red, green and blue from 0 to 1. */
const fogColor = [16 / 255, 16 / 255, 32 / 255];

/** How much of its own colour a surface keeps and how much of the fog's it gets, by where it is (measured in 3.0.1). */
const states = {
  shadow: [0.499, 0.35],
  dark: [0.13, 0.108],
  darkShadow: [0.303, 0.592],
} as const;

/**
 * What HD leaves of the ground's and the water's light in the fog of war, halfway to the dark, and outside where that
 * shows faintly (measured in 3.0.1; the water's halfway is
 * not, but follows the game's [FogOfWar] colours as the others do).
 */
const inLight = {
  ground: { fogged: [0.154, 0.154, 0.154], outside: [0.0197, 0.0197, 0.0197] },
  water: { fogged: [0.095, 0.095, 0.19], outside: [0.027, 0.027, 0.061] },
  // Things': its FoggedObject, and three quarters of that as they show in the dark.
  things: { fogged: [0.0513, 0.0513, 0.117], outside: [0.0296, 0.0296, 0.0648] },
} as const;

const { outside, quartersAcross } = groundRules;
const { cellSize } = pathingRules;

/** The cells on the card (two channels: in a baked shadow, dark), the map's bottom-left corner and how many there are. */
export type Dark = {
  texture: WebGLTexture;
  origin: [number, number];
  cells: [number, number];
  /** Whether to show the baked shadows, and the dark outside the playable area and on the boundary. */
  shadows: boolean;
  outside: boolean;
  /** Whether what lies outside shows faintly in HD; else it is black. */
  faint: boolean;
};

/** How many tiles, and how many of their pathing cells, a block of the dark has across. */
export const blockTiles = 4;
const blockCells = blockTiles * quartersAcross;

/** Gives every two cells that meet at a block's edge their mean, along one way: `step` cells apart, `lines` of them. */
function joinBlocks(cells: Uint8Array, count: number, step: number, lines: number, next: number) {
  for (let edge = blockCells; edge < count; edge += blockCells) {
    for (let line = 0; line < lines; line++) {
      for (let channel = 0; channel < 2; channel++) {
        const after = (edge * step + line * next) * 2 + channel;
        const before = after - step * 2;
        const mean = ((cells[before] ?? 0) + (cells[after] ?? 0)) / 2;
        cells[before] = mean;
        cells[after] = mean;
      }
    }
  }
}

/**
 * How many pathing cells there are, and every one's two bytes, row 0 at the bottom: 255 in a baked shadow, and 255 dark; where
 * they lie in `blocks`, as Classic's do, those at the blocks' edges have the mean of the cells that meet there.
 */
export function darkCells(
  terrain: Pick<Terrain, "columns" | "rows" | "tiles" | "shadows">,
  blocks: boolean,
): { across: number; down: number; cells: Uint8Array } {
  const across = Math.max(terrain.columns - 1, 0);
  const width = across * quartersAcross;
  const height = Math.max(terrain.rows - 1, 0) * quartersAcross;
  const cells = new Uint8Array(width * height * 2);
  for (const [cell, shadow] of terrain.shadows.entries()) cells[cell * 2] = shadow;
  for (const [tile, flags] of terrain.tiles.entries()) {
    if ((flags & outside) === 0) continue;
    const left = (tile % across) * quartersAcross;
    const bottom = Math.floor(tile / across) * quartersAcross;
    for (let y = Math.max(bottom - 1, 0); y <= Math.min(bottom + quartersAcross, height - 1); y++) {
      for (let x = Math.max(left - 1, 0); x <= Math.min(left + quartersAcross, width - 1); x++) {
        cells[(y * width + x) * 2 + 1] = 255;
      }
    }
  }
  if (blocks) {
    joinBlocks(cells, width, 1, height, width);
    joinBlocks(cells, height, width, width, 1);
  }
  return { across: width, down: height, cells };
}

/** The uniforms `darkGlsl` reads. */
export const darkUniforms = ["darkMap", "darkOrigin", "darkCells", "darkShown", "darkFaint"];

/** The texture unit the cells are bound to, in every program that shades by them. */
const darkUnit = 10;

const vector = (parts: readonly number[]) => `vec${parts.length}(${parts.join(", ")})`;

/**
 * `vec2 darkAt(vec3 world)`: how deep in a baked shadow, and how dark, a point is, 0 to 1;
 * `vec3 darkened(vec3 rgb, vec3 world)`: a surface's colour there as Classic darkens it, and `thingDarkened` a thing's;
 * `vec3 outside(vec3 light, vec3 world)`, `waterOutside`, `thingOutside`: the ground's, the water's and a thing's linear light
 * there in HD, `float inDark(vec3 world)` how dark it is.
 */
export const darkGlsl = `
uniform sampler2D darkMap;
uniform vec2 darkOrigin;
uniform vec2 darkCells;
uniform vec2 darkShown; // the shadows, the dark
uniform bool darkFaint;
vec2 darkAt(vec3 world) {
  if (darkShown == vec2(0.0)) return vec2(0.0);
  // All of it lies an eighth of a cell to the left and down (measured).
  vec2 at = (world.xy - darkOrigin) / ${cellSize}.0 + 0.125;
  vec2 block = floor(at / ${blockCells}.0) * ${blockCells}.0;
  // The sixteen cells' middles over four tiles, the first and the last on their edges.
  vec2 cell = block + (at - block) * (${blockCells - 1}.0 / ${blockCells}.0);
  return texture(darkMap, (cell + 0.5) / darkCells).rg * darkShown;
}
vec3 darkened(vec3 rgb, vec3 world) {
  vec2 dark = darkAt(world);
  vec2 state = mix(mix(vec2(1.0, 0.0), ${vector(states.shadow)}, dark.x),
    mix(${vector(states.dark)}, ${vector(states.darkShadow)}, dark.x), dark.y);
  return rgb * state.x + vec3(${fogColor.map((part) => part.toFixed(4)).join(", ")}) * state.y;
}
vec3 thingDarkened(vec3 rgb, vec3 world) {
  return rgb * mix(1.0, ${states.dark[0]}, darkAt(world).y);
}
float inDark(vec3 world) {
  return texture(darkMap, (world.xy - darkOrigin) / ${cellSize}.0 / darkCells).g * darkShown.y;
}
vec3 leftOf(vec3 fogged, vec3 least, float dark) {
  return dark < 0.5 ? mix(vec3(1.0), fogged, dark * 2.0)
    : mix(fogged, darkFaint ? least : vec3(0.0), dark * 2.0 - 1.0);
}
vec3 outside(vec3 light, vec3 world) {
  return light * leftOf(${vector(inLight.ground.fogged)}, ${vector(inLight.ground.outside)}, inDark(world));
}
vec3 waterOutside(vec3 light, vec3 world) {
  return light * leftOf(${vector(inLight.water.fogged)}, ${vector(inLight.water.outside)}, inDark(world));
}
vec3 thingOutside(vec3 light, vec3 world) {
  return light * leftOf(${vector(inLight.things.fogged)}, ${vector(inLight.things.outside)}, inDark(world));
}`;

/** Sets `darkGlsl`'s uniforms on the program in use; null for none. */
export function setDarkUniforms(
  gl: WebGL2RenderingContext,
  uniforms: Record<string, WebGLUniformLocation | null>,
  dark: Dark | null,
): void {
  gl.uniform1i(uniforms.darkMap ?? null, darkUnit);
  gl.uniform2f(uniforms.darkShown ?? null, dark?.shadows ? 1 : 0, dark?.outside ? 1 : 0);
  gl.uniform1i(uniforms.darkFaint ?? null, dark?.faint ? 1 : 0);
  if (!dark) return;
  gl.uniform2f(uniforms.darkOrigin ?? null, ...dark.origin);
  gl.uniform2f(uniforms.darkCells ?? null, ...dark.cells);
  gl.activeTexture(gl.TEXTURE0 + darkUnit);
  gl.bindTexture(gl.TEXTURE_2D, dark.texture);
}
