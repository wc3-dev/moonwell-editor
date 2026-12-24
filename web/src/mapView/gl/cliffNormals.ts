/**
 * How a cliff's vertices are lit where its model ends, so no seam shows between two cliffs or a cliff and the ground:
 * at a corner of the ground grid as the ground there, anywhere else on its tile's edge by the mean of the normals every
 * cliff has at that place. Inside its tile a vertex keeps its model's normal. HD's city cliffs have hard edges, which the
 * mean would round: they keep their models' normals everywhere but at the ground's corners. These
 * are the rules that give what the game shows (seen in 3.0.1).
 */
import { groundRules } from "../../bridge/index.ts";
import type { Terrain } from "../terrain.ts";
import { instanceFloats } from "./batches.ts";

const { tileSize } = groundRules;

/** The geosets' vertices of a cliff model, and its copies' matrices (see batches.ts), which differ only in their place. */
export type CliffCopies = {
  instances: Float32Array;
  /** The numbers of the copies that count. */
  copies: readonly number[];
  /** Whether its edges keep its model's normals (HD's city cliffs). */
  hard: boolean;
  geosets: { positions: Float32Array; normals: Float32Array }[];
};

/** Whether a cliff model's edges are hard in HD: a city cliff's or a city ramp's. */
export function hardEdged(model: string): boolean {
  return /[\\/]citycliff/i.test(model);
}

/** Whether `at`, across from the terrain's edge, is on a line of the ground grid. */
function onGrid(at: number): boolean {
  return Math.abs(at - Math.round(at / tileSize) * tileSize) < 0.5;
}

/** The vertices of a model that stands at a corner of the grid. */
type Shape = {
  /** Every vertex's normal, turned as the copies are. */
  normals: Float32Array;
  /** Those at a corner of the grid: their number, and how many columns and rows they lie from the model's place. */
  corners: { vertex: number; column: number; row: number }[];
  /** Those elsewhere on the edge of a tile: their number, and where they lie from there. */
  edges: { vertex: number; x: number; y: number; z: number }[];
};

function shapeOf(
  { instances, copies, hard }: CliffCopies,
  { positions, normals }: CliffCopies["geosets"][number],
): Shape {
  const first = (copies[0] ?? 0) * instanceFloats;
  const turned = (from: Float32Array, at: number, axis: number) =>
    (instances[first + axis] ?? 0) * (from[at] ?? 0) +
    (instances[first + 4 + axis] ?? 0) * (from[at + 1] ?? 0) +
    (instances[first + 8 + axis] ?? 0) * (from[at + 2] ?? 0);
  const shape: Shape = { normals: new Float32Array(normals.length), corners: [], edges: [] };
  for (let vertex = 0; vertex < positions.length / 3; vertex++) {
    const at = vertex * 3;
    for (let axis = 0; axis < 3; axis++) shape.normals[at + axis] = turned(normals, at, axis);
    const [x, y, z] = [
      turned(positions, at, 0),
      turned(positions, at, 1),
      turned(positions, at, 2),
    ];
    if (onGrid(x) && onGrid(y)) {
      const [column, row] = [Math.round(x / tileSize), Math.round(y / tileSize)];
      shape.corners.push({ vertex, column, row });
    } else if (!hard && (onGrid(x) || onGrid(y))) shape.edges.push({ vertex, x, y, z });
  }
  return shape;
}

/**
 * Each geoset's normals, turned as its copies are: three numbers a vertex, one of the copies that count after another.
 * @param falls How the ground falls at each corner (`slopes`).
 */
export function cliffNormals(
  cliffs: readonly CliffCopies[],
  { columns, rows, left, bottom }: Pick<Terrain, "columns" | "rows" | "left" | "bottom">,
  falls: Float32Array,
): Float32Array[][] {
  // The sum of the normals at each place on a tile's edge, three numbers each, and which of them each vertex there takes.
  const places = new Map<number, number>();
  const sums: number[] = [];
  const taking: { out: Float32Array; takes: Int32Array; edges: Shape["edges"]; size: number }[] =
    [];
  const all = cliffs.map((cliff) => {
    const { instances, copies, geosets } = cliff;
    return geosets.map((geoset) => {
      const { normals, corners, edges } = shapeOf(cliff, geoset);
      const size = normals.length;
      const out = new Float32Array(copies.length * size);
      const takes = new Int32Array(copies.length * edges.length);
      for (const [nth, copy] of copies.entries()) {
        const own = nth * size;
        const x = (instances[copy * instanceFloats + 12] ?? 0) - left;
        const y = (instances[copy * instanceFloats + 13] ?? 0) - bottom;
        const z = instances[copy * instanceFloats + 14] ?? 0;
        out.set(normals, own);
        const [column, row] = [Math.round(x / tileSize), Math.round(y / tileSize)];
        for (const corner of corners) {
          const across = Math.min(Math.max(column + corner.column, 0), columns - 1);
          const up = Math.min(Math.max(row + corner.row, 0), rows - 1);
          const from = (up * columns + across) * 2;
          const at = own + corner.vertex * 3;
          out[at] = (falls[from] ?? 0) / (tileSize * 2);
          out[at + 1] = (falls[from + 1] ?? 0) / (tileSize * 2);
          out[at + 2] = 1;
        }
        for (const [index, edge] of edges.entries()) {
          const flat = Math.round(x + edge.x) * 131072 + Math.round(y + edge.y);
          const place = flat * 8192 + Math.round(z + edge.z) + 4096;
          let sum = places.get(place);
          if (sum === undefined) {
            sum = sums.length;
            sums.push(0, 0, 0);
            places.set(place, sum);
          }
          takes[nth * edges.length + index] = sum;
          for (let axis = 0; axis < 3; axis++) {
            sums[sum + axis] = (sums[sum + axis] ?? 0) + (normals[edge.vertex * 3 + axis] ?? 0);
          }
        }
      }
      taking.push({ out, takes, edges, size });
      return out;
    });
  });
  for (const { out, takes, edges, size } of taking) {
    for (const [index, sum] of takes.entries()) {
      const edge = index % edges.length;
      const at = ((index - edge) / edges.length) * size + (edges[edge]?.vertex ?? 0) * 3;
      for (let axis = 0; axis < 3; axis++) out[at + axis] = sums[sum + axis] ?? 0;
    }
  }
  return all;
}
