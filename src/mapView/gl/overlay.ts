/**
 * The grid, the regions and the pathing over the surfaces: shaders paint them by where each pixel is on the map, so they follow
 * the ground through every edit with nothing to build, however large the map is. In Classic each surface's own does.
 * Painting every one the same, with the same strength, comes out as one sheet laid over the blended picture: through the
 * ground's texture passes and the water over it alike. In HD and Definitive Edition the water covers what is behind it, and
 * the fog comes after what is solid, so only the water paints them itself, and a pass does over the rest (overlayPass.ts).
 */
import { groundRules, pathingRules } from "../../bridge/index.ts";
import type { GridSize, PathingView } from "../layers.ts";
import type { PathingCells } from "../shown.ts";
import type { Rgb } from "./color.ts";
import { byteTexture } from "./program.ts";
import { type RegionTextures, regionsGlsl } from "./regions.ts";
import { bindTexture, type UniformsIn } from "./uniforms.ts";

const { cellSize, notWalkable, notFlyable, notBuildable, notFloatable } = pathingRules;
const { tileSize } = groundRules;
/** World Editor's large grid. */
const large = 512;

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
  gridColor: Rgb;
  mask: [number, number, number];
  /** The cells, a byte each; a single empty one while there are none. */
  cells: WebGLTexture;
  /** The regions of the cells, and the list of them (regions.ts); null for none. */
  regions: RegionTextures["made"];
  /** The map's bottom-left corner, which the grid's lines and the cells count from. */
  origin: [number, number];
};

export const overlayUniforms = [
  "gridEvery",
  "gridColor",
  "pathingBits",
  "pathing",
  "regionCells",
  "regionList",
  "regionsShown",
  "overlayOrigin",
] as const;

/**
 * The texture units the cells are bound to, in every program that paints them. The regions' are past the sixteen that a fragment
 * shader has at least: those are how many it may read, not which, and WebGL2 has at least thirty-two.
 */
const cellUnits = { pathing: 8, regions: 16, list: 17 };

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

/** Whether it paints anything at all. */
export const paints = ({ grid, mask, regions }: Overlay): boolean =>
  grid > 0 || regions !== null || mask.some((bits) => bits !== 0);

/**
 * `vec3 overlaid(vec3 rgb, vec3 world)`: a colour with all that is painted over it where it is on the map; `overlaidAlong` the same
 * for one whose place goes so far from a pixel to the one on its right, and to the one above it. The grid's lines are a pixel wide, a tile's and the large grid's stronger; lines that
 * would stand closer than a few pixels fade out, and a cliff's upright faces take none (they would fill with one).
 */
export const overlayGlsl = `
precision highp usampler2D;
uniform float gridEvery;
uniform vec3 gridColor;
uniform uvec3 pathingBits;
uniform usampler2D pathing;
uniform usampler2D regionCells;
uniform bool regionsShown;
uniform vec2 overlayOrigin;
float gridLine(vec2 at, vec2 pixel, float every) {
  vec2 off = abs(fract(at / every - 0.5) - 0.5) * every / pixel;
  vec2 line = clamp(1.5 - off, 0.0, 1.0) * clamp(every / pixel / 4.0 - 1.0, 0.0, 1.0);
  return max(line.x, line.y);
}
uvec4 cellAt(usampler2D cells, vec2 at) {
  ivec2 cell = ivec2(floor(at / ${cellSize.toFixed(1)}));
  return texelFetch(cells, clamp(cell, ivec2(0), textureSize(cells, 0) - 1), 0);
}
${regionsGlsl}
vec3 overlaidAlong(vec3 rgb, vec3 world, vec3 right, vec3 up) {
  vec2 at = world.xy - overlayOrigin;
  if (regionsShown) rgb = withRegions(rgb, cellAt(regionCells, at), at, right.xy, up.xy);
  if (pathingBits != uvec3(0u)) {
    vec3 paint = vec3(notEqual(uvec3(cellAt(pathing, at).r) & pathingBits, uvec3(0u)));
    if (paint != vec3(0.0)) rgb = mix(rgb, paint, 0.5);
  }
  if (gridEvery > 0.0) {
    vec2 pixel = max(abs(right.xy) + abs(up.xy), vec2(1e-4));
    const float tile = ${tileSize}.0;
    const float large = ${large}.0;
    float line = gridLine(at, pixel, gridEvery) * (gridEvery < tile ? 0.3 : gridEvery < large ? 0.45 : 0.75);
    if (gridEvery < tile) line = max(line, gridLine(at, pixel, tile) * 0.55);
    if (gridEvery < large) line = max(line, gridLine(at, pixel, large) * 0.75);
    vec3 face = cross(right, up);
    if (abs(face.z) > 0.25 * length(face)) rgb = mix(rgb, gridColor, line);
  }
  return rgb;
}
vec3 overlaid(vec3 rgb, vec3 world) {
  return overlaidAlong(rgb, world, dFdx(world), dFdy(world));
}`;

/** Sets `overlayGlsl`'s uniforms on the program in use; null paints nothing. */
export function setOverlayUniforms(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof overlayUniforms>,
  overlay: Overlay | null,
): void {
  // The samplers of whole numbers must never share a unit with another kind of texture, painting or not.
  gl.uniform1i(uniforms.pathing, cellUnits.pathing);
  gl.uniform1i(uniforms.regionCells, cellUnits.regions);
  gl.uniform1i(uniforms.regionList, cellUnits.list);
  gl.uniform1i(uniforms.regionsShown, overlay?.regions ? 1 : 0);
  gl.uniform1f(uniforms.gridEvery, overlay?.grid ?? 0);
  gl.uniform3ui(uniforms.pathingBits, ...(overlay?.mask ?? ([0, 0, 0] as const)));
  if (!overlay) return;
  gl.uniform3f(uniforms.gridColor, ...overlay.gridColor);
  gl.uniform2f(uniforms.overlayOrigin, ...overlay.origin);
  bindTexture(gl, cellUnits.pathing, overlay.cells);
  if (!overlay.regions) return;
  bindTexture(gl, cellUnits.regions, overlay.regions.cells);
  bindTexture(gl, cellUnits.list, overlay.regions.list);
}
