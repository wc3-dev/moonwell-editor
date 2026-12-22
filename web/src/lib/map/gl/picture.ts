/** The whole map from straight above, for the minimap: how it fits a square picture, and its pixels' order. */
import { mat4 } from "gl-matrix";

/** Higher than any ground or model, and far enough for the water to be seen from straight above. */
const height = 30000;

/** Where the map goes in a square picture of `size` pixels, and the view that draws it there, north up. */
export type PictureView = {
  x: number;
  y: number;
  width: number;
  height: number;
  matrix: mat4;
  eye: [number, number, number];
};

/** A map from `left`, `bottom`, `across` by `up` world units, letterboxed in the middle to keep its shape. */
export function pictureView(
  left: number,
  bottom: number,
  across: number,
  up: number,
  size: number,
): PictureView {
  const scale = size / Math.max(across, up);
  const width = Math.max(1, Math.round(across * scale));
  const tall = Math.max(1, Math.round(up * scale));
  const matrix = mat4.ortho(mat4.create(), -across / 2, across / 2, -up / 2, up / 2, 1, height * 2);
  const x = left + across / 2;
  const y = bottom + up / 2;
  // The camera looks down the z axis with north up: only a move.
  mat4.translate(matrix, matrix, [-x, -y, -height]);
  return {
    x: Math.floor((size - width) / 2),
    y: Math.floor((size - tall) / 2),
    width,
    height: tall,
    matrix,
    eye: [x, y, height * 100],
  };
}

/** The rows of a square picture of four bytes a pixel in the other order: WebGL reads the bottom row first. */
export function flipRows(pixels: Uint8Array, size: number): Uint8ClampedArray<ArrayBuffer> {
  const flipped = new Uint8ClampedArray(pixels.length);
  const row = size * 4;
  for (let line = 0; line < size; line++) {
    flipped.set(pixels.subarray(line * row, (line + 1) * row), (size - 1 - line) * row);
  }
  return flipped;
}
