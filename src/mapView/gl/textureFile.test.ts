import { describe, expect, it, vi } from "vitest";
import type { Use } from "../../bridge/index.ts";
import type { FileReading } from "./modelStore.ts";
import { loadTexture, type Make } from "./textureFile.ts";
import { dropTexture } from "./textures.ts";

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

/** Files that are read, and how; the whole of one comes when the test says so. */
function reader(short: Uint8Array<ArrayBuffer> | null, whole = short) {
  const reads: FileReading[] = [];
  let come = () => {};
  const read = async <T>(_: string, use: Use<T>, how: FileReading = {}): Promise<T | null> => {
    reads.push(how);
    if (!how.later) return short && use(short);
    await new Promise<void>((resolve) => {
      come = resolve;
    });
    return whole && use(whole);
  };
  return { reads, read, come: () => come() };
}

const made = {} as WebGLTexture;

describe("a texture", () => {
  it("shows with its small images first, and gets the others into the same one later", async () => {
    const files = reader(dds(1024, 2), dds(1024));
    const make = vi.fn<Make>((_, before) => before ?? made);
    const sharper = vi.fn();

    expect(await loadTexture(files, "a.dds", make, sharper)).toBe(made);
    expect(files.reads).toEqual([{ side: 256 }, { later: true }]);
    expect([make.mock.calls.length, sharper.mock.calls.length]).toEqual([1, 0]);

    files.come();
    await vi.waitFor(() => expect(sharper).toHaveBeenCalledOnce());
    expect(make.mock.calls.map(([bytes, before]) => [bytes.length, before])).toEqual([
      [dds(1024, 2).length, undefined],
      [dds(1024).length, made],
    ]);
  });

  it("gets nothing more once it was dropped", async () => {
    const files = reader(dds(1024, 2), dds(1024));
    const gone = {} as WebGLTexture;
    const make = vi.fn<Make>(() => gone);
    const sharper = vi.fn();
    await loadTexture(files, "a.dds", make, sharper);
    const deleteTexture = vi.fn();
    dropTexture({ deleteTexture } as unknown as WebGL2RenderingContext, gone);
    files.come();
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(deleteTexture).toHaveBeenCalledWith(gone);
    expect([make.mock.calls.length, sharper.mock.calls.length]).toEqual([1, 0]);
  });

  it("does not ask for a frame when the others cannot be read", async () => {
    const files = reader(dds(1024, 2), null);
    const sharper = vi.fn();
    await loadTexture(files, "a.dds", () => made, sharper);
    files.come();
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(sharper).not.toHaveBeenCalled();
  });

  it("that is there in whole is read once, with as long a side as was asked for", async () => {
    const files = reader(dds(256));
    expect(await loadTexture(files, "a.dds", () => made, vi.fn(), 512)).toBe(made);
    expect(files.reads).toEqual([{ side: 512 }]);
  });

  it("is none without a file, where that cannot be read, or where the reading fails", async () => {
    const sharper = vi.fn();
    expect(await loadTexture(reader(null), "a.dds", () => made, sharper)).toBeNull();
    const files = reader(dds(1024, 2));
    expect(await loadTexture(files, "a.dds", () => null, sharper)).toBeNull();
    expect(files.reads).toHaveLength(1);
    const lost = { read: () => Promise.reject(new Error("The connection is lost.")) };
    expect(await loadTexture(lost, "a.dds", () => made, sharper)).toBeNull();
    expect(sharper).not.toHaveBeenCalled();
  });
});
