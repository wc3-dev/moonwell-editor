import type { mat4 } from "gl-matrix";

/** A row of a matrix, 0 for the first: gl-matrix keeps one column after the other. */
export function rowOf(m: mat4, row: number): [number, number, number, number] {
  return [m[row] ?? 0, m[4 + row] ?? 0, m[8 + row] ?? 0, m[12 + row] ?? 0];
}
