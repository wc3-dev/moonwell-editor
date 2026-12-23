/**
 * How a cliff's vertices are lit where its model ends, so no seam shows between two cliffs or a cliff and the ground:
 * at a corner of the ground grid as the ground there, anywhere else on its tile's edge by the mean of the normals every
 * cliff has at that place. Inside its tile a vertex keeps its model's normal. HD's city cliffs have hard edges, which the
 * mean would round: they keep their models' normals everywhere but at the ground's corners. These
 * are the rules that give what the game shows (seen in 3.0.1).
 */
import { groundRules } from "../../bridge/index.ts";
import { slopes, type Terrain } from "../terrain.ts";
import { instanceFloats } from "./batches.ts";

const { tileSize } = groundRules;

/** The copies of a cliff model: their matrices (see batches.ts) and its geosets' vertices. */
export type CliffCopies = {
  instances: Float32Array;
  count: number;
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

/** Each geoset's normals, turned as its copies are: three numbers a vertex, copy after copy. */
export function cliffNormals(cliffs: readonly CliffCopies[], terrain: Terrain): Float32Array[][] {
  const falls = slopes(terrain);
  const { columns, rows, left, bottom } = terrain;
  // The sum of the normals at each place on a tile's edge, and which vertices take it: their array, their place in it.
  const sums = new Map<number, [number, number, number]>();
  const takers: { out: Float32Array; at: number; sum: [number, number, number] }[] = [];
  const all = cliffs.map(({ instances, count, hard, geosets }) =>
    geosets.map(({ positions, normals }) => {
      const vertices = positions.length / 3;
      const out = new Float32Array(count * vertices * 3);
      for (let copy = 0; copy < count; copy++) {
        const m = copy * instanceFloats;
        const turn = (from: Float32Array, i: number, row: number) =>
          (instances[m + row] ?? 0) * (from[i] ?? 0) +
          (instances[m + 4 + row] ?? 0) * (from[i + 1] ?? 0) +
          (instances[m + 8 + row] ?? 0) * (from[i + 2] ?? 0);
        for (let vertex = 0; vertex < vertices; vertex++) {
          const i = vertex * 3;
          const at = (copy * vertices + vertex) * 3;
          const x = turn(positions, i, 0) + (instances[m + 12] ?? 0) - left;
          const y = turn(positions, i, 1) + (instances[m + 13] ?? 0) - bottom;
          const [acrossX, acrossY] = [onGrid(x), onGrid(y)];
          if (acrossX && acrossY) {
            const column = Math.min(Math.max(Math.round(x / tileSize), 0), columns - 1);
            const row = Math.min(Math.max(Math.round(y / tileSize), 0), rows - 1);
            const corner = (row * columns + column) * 2;
            out.set(
              [(falls[corner] ?? 0) / (tileSize * 2), (falls[corner + 1] ?? 0) / (tileSize * 2), 1],
              at,
            );
            continue;
          }
          const normal: [number, number, number] = [
            turn(normals, i, 0),
            turn(normals, i, 1),
            turn(normals, i, 2),
          ];
          if (hard || (!acrossX && !acrossY)) {
            out.set(normal, at);
            continue;
          }
          const z = turn(positions, i, 2) + (instances[m + 14] ?? 0);
          const place = (Math.round(x) * 131072 + Math.round(y)) * 8192 + Math.round(z) + 4096;
          let sum = sums.get(place);
          if (sum) {
            sum[0] += normal[0];
            sum[1] += normal[1];
            sum[2] += normal[2];
          } else {
            sum = normal;
            sums.set(place, sum);
          }
          takers.push({ out, at, sum });
        }
      }
      return out;
    }),
  );
  for (const { out, at, sum } of takers) out.set(sum, at);
  return all;
}
