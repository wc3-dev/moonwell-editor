/**
 * Pictures in a TGA, which a map can have in the place of a texture: read as the core reads them for icons and pathing maps
 * (`Textures` there), of 8, 24 or 32 bits a pixel, with or without runs.
 */

import { isTooLarge } from "./pictureSize.ts";

/** Where a TGA's pixels begin, but for the text that can come before them. */
const headerBytes = 18;

/** The most pixels in one run. */
const longestRun = 128;

/** A TGA's pixels as RGBA, the top row first; null when the file is none of those kinds, or damaged. */
export function decodedTga(
  bytes: Uint8Array,
): { width: number; height: number; data: Uint8Array } | null {
  // It has no mark: the third byte is its kind, 2 or 10 for colour, 3 or 11 for grey.
  const kind = bytes[2] ?? 0;
  if (bytes.length < headerBytes || bytes[1] !== 0 || ![2, 3, 10, 11].includes(kind)) return null;
  const view = new DataView(bytes.buffer, bytes.byteOffset, headerBytes);
  const [width, height] = [view.getUint16(12, true), view.getUint16(14, true)];
  const size = view.getUint8(16) / 8;
  if (![1, 3, 4].includes(size) || !width || !height || isTooLarge({ width, height })) return null;
  const inRuns = kind >= 10;
  const stored = bytes.subarray(headerBytes + view.getUint8(0));
  const length = width * height * size;
  // No more memory is taken than the file can fill, whatever its header says.
  if (length > (inRuns ? (stored.length / (1 + size)) * longestRun * size : stored.length))
    return null;
  const pixels = inRuns ? unpacked(stored, size, length) : stored;
  if (!pixels) return null;
  const bottomFirst = (view.getUint8(17) & 0x20) === 0;
  const data = new Uint8Array(width * height * 4);
  for (let y = 0; y < height; y++) {
    const row = (bottomFirst ? height - 1 - y : y) * width * size;
    for (let x = 0; x < width; x++) {
      const from = row + x * size;
      const to = (y * width + x) * 4;
      // Blue comes first in the file.
      data[to] = pixels[from + (size === 1 ? 0 : 2)] as number;
      data[to + 1] = pixels[from + (size === 1 ? 0 : 1)] as number;
      data[to + 2] = pixels[from] as number;
      data[to + 3] = size === 4 ? (pixels[from + 3] as number) : 255;
    }
  }
  return { width, height, data };
}

// The pixels of a file's runs: a byte with the run's length, then one pixel for all of it, or each pixel. Null when they end too
// soon.
function unpacked(runs: Uint8Array, size: number, length: number): Uint8Array | null {
  const pixels = new Uint8Array(length);
  for (let to = 0, at = 0; to < length; ) {
    const head = runs[at++];
    if (head === undefined) return null;
    const run = Math.min(((head % longestRun) + 1) * size, length - to);
    const stored = head >= longestRun ? size : run;
    if (runs.length - at < stored) return null;
    for (let i = 0; i < run; i++) pixels[to + i] = runs[at + (i % stored)] as number;
    at += stored;
    to += run;
  }
  return pixels;
}
