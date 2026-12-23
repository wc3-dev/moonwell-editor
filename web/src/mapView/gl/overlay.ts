/**
 * The grid and the pathing over the surfaces: the ground's, the cliffs' and the water's shaders paint them by where
 * each pixel is on the map, so they follow the ground through every edit with nothing to build, however large the map
 * is. Painting every surface the same, with the same strength, comes out as one sheet laid over the blended picture:
 * through the ground's texture passes and the water over it alike.
 */
import { groundRules, pathingRules } from "../../bridge/index.ts";
import type { GridSize, PathingView } from "../layers.ts";
import { byteTexture } from "./program.ts";

const { cellSize, notWalkable, notFlyable, notBuildable, notFloatable } = pathingRules;
const { tileSize } = groundRules;
/** World Editor's large grid. */
const large = 512;

/** The map's pathing (`/terrain/pathing`): a byte a cell, row by row from the bottom left, its bits `pathingRules`'. */
export type PathingCells = { columns: number; rows: number; cells: Uint8Array };

/** Reads the core's bytes of the pathing; null when there is none. */
export function readPathing(buffer: ArrayBuffer): PathingCells | null {
  if (buffer.byteLength < 8) return null;
  const size = new DataView(buffer);
  const columns = size.getInt32(0, true);
  const rows = size.getInt32(4, true);
  const cells = new Uint8Array(buffer, 8);
  return columns > 0 && rows > 0 && cells.length === columns * rows
    ? { columns, rows, cells }
    : null;
}

/** How far apart the grid's lines are; 0 for no grid. */
export function gridSpacing(grid: GridSize): number {
  return { none: 0, large, medium: tileSize, small: cellSize }[grid];
}

/**
 * The bits of a cell that paint it red, green and blue, as World Editor's colours: not walkable red,
 * not flyable green, not buildable blue. The naval view paints in red what ships cannot float on.
 */
export function pathingMask(view: PathingView): [number, number, number] {
  if (view === "ground") return [notWalkable, notFlyable, notBuildable];
  if (view === "naval") return [notFloatable, 0, 0];
  return [0, 0, 0];
}

/** What one frame paints over the surfaces. */
export type Overlay = {
  grid: number;
  mask: [number, number, number];
  /** The cells, a byte each; a single empty one while there are none. */
  cells: WebGLTexture;
  /** The map's bottom-left corner, which the grid's lines and the cells count from. */
  origin: [number, number];
};

export const overlayUniforms = ["gridEvery", "pathingBits", "pathing", "overlayOrigin"];

/** The texture unit the cells are bound to, in every program that paints them. */
const cellUnit = 8;

/** The cells on the card. */
export class PathingTexture {
  texture: WebGLTexture;

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.texture = byteTexture(gl, 1, 1, 1, new Uint8Array(1));
  }

  set(cells: PathingCells | null): void {
    const { gl } = this;
    gl.deleteTexture(this.texture);
    this.texture = cells
      ? byteTexture(gl, cells.columns, cells.rows, 1, cells.cells)
      : byteTexture(gl, 1, 1, 1, new Uint8Array(1));
  }

  dispose(): void {
    this.gl.deleteTexture(this.texture);
  }
}

/**
 * `vec3 overlaid(vec3 rgb, vec3 world)`. The grid's lines are a pixel wide, a tile's and the large grid's stronger; lines that
 * would stand closer than a few pixels fade out, and a cliff's upright faces take none (they would fill with one).
 */
export const overlayGlsl = `
precision highp usampler2D;
uniform float gridEvery;
uniform uvec3 pathingBits;
uniform usampler2D pathing;
uniform vec2 overlayOrigin;
float gridLine(vec2 at, vec2 pixel, float every) {
  vec2 off = abs(fract(at / every - 0.5) - 0.5) * every / pixel;
  vec2 line = clamp(1.5 - off, 0.0, 1.0) * clamp(every / pixel / 4.0 - 1.0, 0.0, 1.0);
  return max(line.x, line.y);
}
vec3 overlaid(vec3 rgb, vec3 world) {
  vec2 at = world.xy - overlayOrigin;
  if (pathingBits != uvec3(0u)) {
    ivec2 cells = textureSize(pathing, 0);
    ivec2 cell = clamp(ivec2(floor(at / ${cellSize.toFixed(1)})), ivec2(0), cells - 1);
    vec3 paint = vec3(notEqual(uvec3(texelFetch(pathing, cell, 0).r) & pathingBits, uvec3(0u)));
    if (paint != vec3(0.0)) rgb = mix(rgb, paint, 0.5);
  }
  if (gridEvery > 0.0) {
    vec2 pixel = max(fwidth(at), vec2(1e-4));
    const float tile = ${tileSize}.0;
    const float large = ${large}.0;
    float line = gridLine(at, pixel, gridEvery) * (gridEvery < tile ? 0.3 : gridEvery < large ? 0.45 : 0.75);
    if (gridEvery < tile) line = max(line, gridLine(at, pixel, tile) * 0.55);
    if (gridEvery < large) line = max(line, gridLine(at, pixel, large) * 0.75);
    vec3 face = cross(dFdx(world), dFdy(world));
    if (abs(face.z) > 0.25 * length(face)) rgb = mix(rgb, vec3(1.0), line);
  }
  return rgb;
}`;

/** Sets `overlayGlsl`'s uniforms on the program in use; null paints nothing. */
export function setOverlayUniforms(
  gl: WebGL2RenderingContext,
  uniforms: Record<string, WebGLUniformLocation | null>,
  overlay: Overlay | null,
): void {
  // The sampler of whole numbers must never share a unit with another kind of texture, painting or not.
  gl.uniform1i(uniforms.pathing ?? null, cellUnit);
  gl.uniform1f(uniforms.gridEvery ?? null, overlay?.grid ?? 0);
  gl.uniform3ui(uniforms.pathingBits ?? null, ...(overlay?.mask ?? ([0, 0, 0] as const)));
  if (!overlay) return;
  gl.uniform2f(uniforms.overlayOrigin ?? null, ...overlay.origin);
  gl.activeTexture(gl.TEXTURE0 + cellUnit);
  gl.bindTexture(gl.TEXTURE_2D, overlay.cells);
}
