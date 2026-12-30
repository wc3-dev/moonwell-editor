/**
 * The regions as they lie on the ground: each fills its ground see-through in its colour, with a border where the user takes hold
 * of it and a stronger mark at each corner. The surfaces' shaders paint them by where each pixel is, so they follow the ground,
 * the cliffs and the water with nothing to build. A texture has the regions of each cell of the map, which lie on the grid of the
 * cells, and another each region's edges, by which a pixel at one of them is painted as far as it lies inside.
 */
import { pathingRules } from "../../bridge/index.ts";
import { regionParts } from "../regionParts.ts";
import type { RegionShape } from "../shown.ts";
import { edgesOf, type Terrain } from "../terrain.ts";
import { rgb } from "./color.ts";
import { floatTexture, numberTexture } from "./program.ts";

/** How many regions show over each other at most; the largest go first. */
const deepest = 4;

/** What is on the card of a map's regions. */
export type RegionPaint = {
  columns: number;
  rows: number;
  /** The regions of each cell, `deepest` a cell from the lowest up, by their places in the list from 1 on; 0 for none. */
  cells: Uint16Array;
  /** How many regions there are. */
  count: number;
  /** The left, bottom, right and top edges of each from the map's corner; then the colour of each, and 1 for one that is chosen. */
  list: Float32Array;
};

/** Puts a region over the others of a cell, and the lowest out when there is no room. */
function put(cells: Uint16Array, at: number, place: number): void {
  let depth = 0;
  while (depth < deepest && cells[at + depth] !== 0) depth++;
  if (depth === deepest) {
    cells.copyWithin(at, at + 1, at + deepest);
    depth--;
  }
  cells[at + depth] = place;
}

/**
 * A map's regions for the card, a smaller one over a larger one and a later one over one as large, as the mouse finds them, and those
 * chosen over all; null for a map without any.
 * @param chosen The numbers of the regions that are chosen.
 */
export function paintOf(
  regions: readonly RegionShape[],
  chosen: ReadonlySet<number>,
  terrain: Terrain,
): RegionPaint | null {
  const { cellSize } = pathingRules;
  const map = edgesOf(terrain);
  const columns = (map.right - map.left) / cellSize;
  const rows = (map.top - map.bottom) / cellSize;
  const count = regions.length;
  if (count === 0 || !columns || !rows) return null;
  const size = (each: RegionShape) => (each.right - each.left) * (each.top - each.bottom);
  const order = regions.toSorted(
    (a, b) => Number(chosen.has(a.number)) - Number(chosen.has(b.number)) || size(b) - size(a),
  );
  const cells = new Uint16Array(columns * rows * deepest);
  const list = new Float32Array(count * 8);
  order.forEach(({ number, color, left, bottom, right, top }, index) => {
    const edges = [left - map.left, bottom - map.bottom, right - map.left, top - map.bottom];
    list.set(edges, index * 4);
    list.set([...rgb(color), Number(chosen.has(number))], (count + index) * 4);
    const [west = 0, south = 0, east = 0, north = 0] = edges.map((edge) => edge / cellSize);
    for (let row = Math.max(Math.floor(south), 0); row < Math.min(north, rows); row++) {
      for (let column = Math.max(Math.floor(west), 0); column < Math.min(east, columns); column++)
        put(cells, (row * columns + column) * deepest, index + 1);
    }
  });
  return { columns, rows, cells, count, list };
}

/** The regions on the card. */
export class RegionTextures {
  /** The regions of each cell, and the list of them; null while there are none. */
  made: { cells: WebGLTexture; list: WebGLTexture } | null = null;

  constructor(private readonly gl: WebGL2RenderingContext) {}

  set(paint: RegionPaint | null): void {
    this.dispose();
    if (!paint) return;
    const { columns, rows, cells, count, list } = paint;
    this.made = {
      cells: numberTexture(this.gl, columns, rows, cells),
      list: floatTexture(this.gl, count, 2, list, 4),
    };
  }

  dispose(): void {
    if (!this.made) return;
    this.gl.deleteTexture(this.made.cells);
    this.gl.deleteTexture(this.made.list);
    this.made = null;
  }
}

/** A number as a shader has it. */
const float = (value: number) => value.toFixed(4);

/**
 * `vec3 withRegions(vec3 rgb, uvec4 here, vec2 at, vec2 across, vec2 down)`: a colour with the regions `here` over it, at a point
 * from the map's corner that goes so far from a pixel to those beside it.
 * Each edge goes evenly over a pixel, and from far away the border stays wide enough to see.
 */
export const regionsGlsl = `
uniform highp sampler2D regionList;
vec3 withRegions(vec3 rgb, uvec4 here, vec2 at, vec2 across, vec2 down) {
  vec2 pixel = max(vec2(length(vec2(across.x, down.x)), length(vec2(across.y, down.y))), 1e-3);
  for (int depth = 0; depth < ${deepest}; depth++) {
    if (here[depth] == 0u) break;
    int place = int(here[depth]) - 1;
    vec4 edges = texelFetch(regionList, ivec2(place, 0), 0);
    vec4 look = texelFetch(regionList, ivec2(place, 1), 0);
    vec2 inside = min(at - edges.xy, edges.zw - at);
    vec2 most = (edges.zw - edges.xy) * ${float(regionParts.share)};
    vec2 border = min(max(vec2(${float(regionParts.border)}), 1.5 * pixel), most);
    vec2 corner = min(max(vec2(${float(regionParts.corner)}), 3.0 * pixel), most);
    vec2 onBorder = clamp((border - inside) / pixel + 0.5, 0.0, 1.0);
    vec2 onCorner = clamp((corner - inside) / pixel + 0.5, 0.0, 1.0);
    float mark = onCorner.x * onCorner.y;
    vec3 strength = mix(vec3(0.2, 0.5, 0.85), vec3(0.3, 0.8, 1.0), look.a);
    float strong = mix(mix(strength.x, strength.y, max(onBorder.x, onBorder.y)), strength.z, mark);
    vec2 covered = clamp(inside / pixel, 0.0, 1.0);
    rgb = mix(rgb, mix(look.rgb, vec3(1.0), mark * look.a), strong * covered.x * covered.y);
  }
  return rgb;
}`;
