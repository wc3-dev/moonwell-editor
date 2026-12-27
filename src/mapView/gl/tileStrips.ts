/** What the passes over the tiles have in common: each tile is a strip of two triangles between its four corners. */
import type { Terrain } from "../terrain.ts";
import type { Uniforms } from "./uniforms.ts";

/**
 * A tile's corners in the order of its two triangles, as columns and rows from its bottom left one: the strip splits it from its
 * lower right to its upper left.
 */
export const tileTriangles = [
  [0, 0],
  [1, 0],
  [0, 1],
  [0, 1],
  [1, 0],
  [1, 1],
] as const;

/** The corners of a tile in the strip's order, as columns and rows from its bottom left one. */
export function tileCorners(gl: WebGL2RenderingContext): WebGLBuffer {
  const corners = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, corners);
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), gl.STATIC_DRAW);
  return corners;
}

/** Has the vertex array in use read the corners, as its first attribute. */
export function readCorners(gl: WebGL2RenderingContext, corners: WebGLBuffer): void {
  gl.bindBuffer(gl.ARRAY_BUFFER, corners);
  gl.enableVertexAttribArray(0);
  gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
}

/** Has the vertex array in use read which tile it draws, a number for each, as its second attribute. */
export function readTiles(gl: WebGL2RenderingContext, tiles: WebGLBuffer): void {
  gl.bindBuffer(gl.ARRAY_BUFFER, tiles);
  gl.enableVertexAttribArray(1);
  gl.vertexAttribIPointer(1, 1, gl.UNSIGNED_INT, 4, 0);
  gl.vertexAttribDivisor(1, 1);
}

/** Tells the program in use how many corners there are across and up, and where the first is. */
export function setCorners(
  gl: WebGL2RenderingContext,
  uniforms: Uniforms<"size" | "origin">,
  { columns, rows, left, bottom }: Pick<Terrain, "columns" | "rows" | "left" | "bottom">,
): void {
  gl.uniform2i(uniforms.size, columns, rows);
  gl.uniform2f(uniforms.origin, left, bottom);
}
