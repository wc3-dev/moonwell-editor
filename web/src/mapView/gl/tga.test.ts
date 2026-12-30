import { expect, test } from "vitest";
import { decodedImage } from "./textures.ts";

/** A TGA's file: its kind, its size, its bits for each pixel, whether the top row comes first, and what it holds. */
const tga = (
  kind: number,
  width: number,
  height: number,
  bits: number,
  top: boolean,
  data: number[],
) =>
  new Uint8Array([
    ...[0, 0, kind, 0, 0, 0, 0, 0, 0, 0, 0, 0],
    ...[width, 0, height, 0, bits, top ? 0x20 : 0],
    ...data,
  ]);

const pixels = (file: Uint8Array) => [...(decodedImage(file)?.data ?? [])];

test("A TGA is read as a texture, with blue first and the bottom row first", () => {
  expect(decodedImage(tga(2, 1, 1, 32, false, [1, 2, 3, 128]))).toEqual({
    width: 1,
    height: 1,
    data: new Uint8Array([3, 2, 1, 128]),
  });
  const rows = [1, 2, 3, 4, 5, 6];
  expect(pixels(tga(2, 1, 2, 24, false, rows))).toEqual([6, 5, 4, 255, 3, 2, 1, 255]);
  expect(pixels(tga(2, 1, 2, 24, true, rows))).toEqual([3, 2, 1, 255, 6, 5, 4, 255]);
  expect(pixels(tga(3, 2, 1, 8, true, [7, 9]))).toEqual([7, 7, 7, 255, 9, 9, 9, 255]);
});

test("A TGA in runs is read, also when a run goes on in the next row", () => {
  // Three pixels alike, then one by itself.
  const runs = [0x82, 1, 2, 3, 0x00, 4, 5, 6];
  const same = [3, 2, 1, 255];
  expect(pixels(tga(10, 2, 2, 24, true, runs))).toEqual([...same, ...same, ...same, 6, 5, 4, 255]);
});

test("A TGA that ends too soon or is of another kind is no texture", () => {
  expect(decodedImage(tga(2, 2, 2, 32, true, [1, 2, 3, 4]))).toBeNull();
  expect(decodedImage(tga(10, 2, 2, 24, true, [0x82, 1, 2, 3, 0x00, 4]))).toBeNull();
  expect(decodedImage(tga(2, 1, 1, 16, true, [1, 2]))).toBeNull();
  expect(decodedImage(tga(1, 1, 1, 8, true, [1]))).toBeNull();
  expect(decodedImage(new Uint8Array(4))).toBeNull();
});
