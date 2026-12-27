import { expect, it, vi } from "vitest";
import type { Use } from "../../bridge/index.ts";
import type { CircleLayer } from "./circles.ts";
import { LayerTextures } from "./layerTextures.ts";
import type { FileReading } from "./modelStore.ts";

/** A DDS of so many texels each way in DXT5, all its images behind each other; without the largest `left` of them. */
function dds(side: number, left = 0): Uint8Array<ArrayBuffer> {
  const sizes: number[] = [];
  for (let each = side; each >= 1; each /= 2) sizes.push(Math.ceil(each / 4) ** 2 * 16);
  const kept = sizes.slice(left).reduce((all, size) => all + size, 0);
  const bytes = new Uint8Array(128 + kept);
  const view = new DataView(bytes.buffer);
  bytes.set(new TextEncoder().encode("DDS "), 0);
  bytes.set(new TextEncoder().encode("DXT5"), 84);
  view.setUint32(8, 0x20000, true);
  view.setUint32(12, side, true);
  view.setUint32(16, side, true);
  view.setUint32(28, sizes.length, true);
  return bytes;
}

it("a circle's picture gets its large images, in the texture the circle has", async () => {
  const made: { side: number }[] = [];
  let bound = { side: 0 };
  const calls: Record<string, (...args: never[]) => unknown> = {
    createTexture: () => made[made.push({ side: 0 }) - 1],
    bindTexture: (_: number, texture: { side: number }) => {
      bound = texture;
    },
    compressedTexImage2D: (...[, level, , side = 0]: number[]) => {
      if (level === 0) bound.side = side;
    },
    getExtension: (name: string) =>
      name.endsWith("_s3tc") ? { COMPRESSED_RGBA_S3TC_DXT5_EXT: 1 } : null,
  };
  const gl = new Proxy(calls, { get: (_, name: string) => calls[name] ?? (() => 1) });
  // The core leaves out the images longer than the side asked for; the whole file comes later.
  const read = async <T>(_: string, use: Use<T>, how: FileReading = {}): Promise<T | null> =>
    use(how.later ? dds(1024) : dds(1024, 2));
  const take = vi.fn();
  const textures = new LayerTextures(
    gl as unknown as WebGL2RenderingContext,
    { read, redraw: () => {} },
    false,
  );
  await textures.ofCircles({ files: ["Small.dds"], take } as unknown as CircleLayer);
  await new Promise((resolve) => setTimeout(resolve, 5));
  expect([take.mock.calls[0]?.[1], made.length]).toEqual([{ side: 1024 }, 1]);
});
