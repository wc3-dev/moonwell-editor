/** The whole map from straight above, for the minimap: how it fits a square picture, letterboxed with north up. */
import { mat4 } from "gl-matrix";
import type { MapRect } from "../../bridge/index.ts";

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

/** A map with these edges, letterboxed in the middle to keep its shape. */
export function pictureView({ left, bottom, right, top }: MapRect, size: number): PictureView {
  const across = Math.max(right - left, 1);
  const up = Math.max(top - bottom, 1);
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

// How a rectangle of the map lies on a square picture: its scale there, and the room left beside it and below.
function laidOn(rect: MapRect, size: number): { scale: number; beside: number; below: number } {
  const [width, height] = [rect.right - rect.left, rect.top - rect.bottom];
  const scale = size / Math.max(width, height, 1);
  return { scale, beside: (size - width * scale) / 2, below: (size - height * scale) / 2 };
}

/** Where a point of the map is on a picture of `rect` that is `size` across, from its top left. */
export function onPicture(rect: MapRect, size: number, x: number, y: number): [number, number] {
  const { scale, beside, below } = laidOn(rect, size);
  return [(x - rect.left) * scale + beside, size - (y - rect.bottom) * scale - below];
}

/** The point of the map a pixel of such a picture shows, kept to the map. */
export function fromPicture(rect: MapRect, size: number, px: number, py: number): [number, number] {
  const { scale, beside, below } = laidOn(rect, size);
  const x = rect.left + (px - beside) / scale;
  const y = rect.bottom + (size - py - below) / scale;
  return [
    Math.min(Math.max(x, rect.left), rect.right),
    Math.min(Math.max(y, rect.bottom), rect.top),
  ];
}

/**
 * A picture of `size` by `size` pixels as WebGL reads it, made one of the page's: solid, where water and models left it
 * see-through.
 */
export function pictureOf(pixels: Uint8Array, size: number): ImageData {
  for (let at = 3; at < pixels.length; at += 4) pixels[at] = 255;
  return new ImageData(flipRows(pixels, size), size, size);
}
