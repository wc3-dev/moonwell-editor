import { describe, expect, it } from "vitest";
import { FrameStore, type Frames, framesOf } from "./frames.ts";

const across = 2048;

/** A context whose textures can be looked into, and how many rows each write had. */
function textures() {
  let bound: { texels: Float32Array } | null = null;
  const writes: number[] = [];
  const gl = {
    createTexture: () => ({ texels: new Float32Array() }),
    deleteTexture: () => {},
    activeTexture: () => {},
    texParameteri: () => {},
    pixelStorei: () => {},
    bindTexture: (_: number, texture: typeof bound) => {
      bound = texture;
    },
    texStorage2D: (...[, , , width, height]: number[]) => {
      if (bound) bound.texels = new Float32Array((width ?? 0) * (height ?? 0) * 4);
    },
    texSubImage2D: (...given: unknown[]) => {
      const [row, rows, values] = [given[3], given[5], given[8]] as [number, number, Float32Array];
      bound?.texels.set(values, row * across * 4);
      writes.push(rows);
    },
  };
  return { gl: gl as unknown as WebGL2RenderingContext, writes };
}

/** So many frames of so many texels, all of them numbered from `start` on. */
const numbered = (texels: number, rows: number, start: number) =>
  Float32Array.from({ length: texels * rows * 4 }, (_, i) => start + (i >> 2));

/** The first number of a texel of a frame, as a shader reads it. */
function read(store: FrameStore, frames: Frames, row: number, texel: number) {
  const { texels } = store.send() as unknown as { texels: Float32Array };
  const [first, wide] = framesOf(frames);
  return texels[(first + row * wide + texel) * 4];
}

describe("FrameStore", () => {
  it("has the frames of every model one after another", () => {
    const store = new FrameStore(textures().gl);
    const [one, two] = [store.put(numbered(5, 3, 0), 5), store.put(numbered(700, 9, 1000), 700)];
    expect([framesOf(one), framesOf(two)]).toEqual([
      [0, 5, 2],
      [15, 700, 8],
    ]);
    expect([read(store, one, 2, 4), read(store, two, 8, 699)]).toEqual([14, 1000 + 8 * 700 + 699]);
  });

  it("writes only the rows with what is new, and all where it needs more room", () => {
    const { gl, writes } = textures();
    const store = new FrameStore(gl);
    const first = store.put(numbered(across, 2, 1), across);
    store.send();
    store.send();
    expect(writes).toEqual([2]);
    const half = store.put(numbered(100, 1, 50000), 100);
    store.send();
    const beside = store.put(numbered(100, 1, 60000), 100);
    store.send();
    // The one before lies in the same row, and stays.
    expect(writes).toEqual([2, 1, 1]);
    expect([read(store, half, 0, 99), read(store, beside, 0, 0)]).toEqual([50099, 60000]);
    const large = store.put(numbered(across, 40, 90000), across);
    store.send();
    expect(writes.at(-1)).toBe(43);
    expect([read(store, first, 1, 0), read(store, large, 39, 5)]).toEqual([
      1 + across,
      90000 + 39 * across + 5,
    ]);
  });

  it("has one frame of a model that has no looks", () => {
    const store = new FrameStore(textures().gl);
    expect(framesOf(store.put(new Float32Array(), 0))).toEqual([0, 0, 0]);
    expect(store.send()).not.toBeNull();
  });
});
