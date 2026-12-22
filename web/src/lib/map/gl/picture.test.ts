import { vec3 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { flipRows, pictureView } from "./picture.ts";

describe("pictureView", () => {
  it("letterboxes a wide map", () => {
    const view = pictureView(-1024, -512, 2048, 1024, 256);
    expect([view.x, view.y, view.width, view.height]).toEqual([0, 64, 256, 128]);
  });

  it("puts the map's corners at the view's, north up", () => {
    const { matrix } = pictureView(100, 200, 512, 1024, 256);
    const at = (x: number, y: number) =>
      [...vec3.transformMat4(vec3.create(), [x, y, 0], matrix)].slice(0, 2);
    expect(at(100, 200)).toEqual([-1, -1]);
    expect(at(612, 1224)).toEqual([1, 1]);
  });
});

describe("flipRows", () => {
  it("swaps the rows and keeps the pixels", () => {
    const pixels = Uint8Array.from({ length: 16 }, (_, i) => i);
    expect([...flipRows(pixels, 2)]).toEqual([
      8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7,
    ]);
  });
});
