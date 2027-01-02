import { describe, expect, it } from "vitest";
import { cutPieces, ddsInfo, decodedImage, isClear, isShort, makeTexture } from "./textures.ts";

/** A DDS file's header with room for its largest image, as Lords_Dirt.dds has it: 512 by 256 DXT5. */
function dds(width: number, height: number, fourCC: string, mipmaps = 1): Uint8Array<ArrayBuffer> {
  const bytes = new Uint8Array(128 + width * height * 2);
  const view = new DataView(bytes.buffer);
  bytes.set([68, 68, 83, 32], 0); // "DDS "
  view.setUint32(4, 124, true);
  view.setUint32(8, 0x1 | 0x2 | 0x4 | 0x1000 | 0x80000 | (mipmaps > 1 ? 0x20000 : 0), true);
  view.setUint32(12, height, true);
  view.setUint32(16, width, true);
  view.setUint32(20, width * height, true);
  view.setUint32(28, mipmaps, true);
  view.setUint32(76, 32, true);
  view.setUint32(80, 0x4, true);
  for (let i = 0; i < 4; i++) bytes[84 + i] = fourCC.charCodeAt(i);
  view.setUint32(108, 0x1000 | (mipmaps > 1 ? 0x400000 | 0x8 : 0), true);
  return bytes;
}

describe("ddsInfo", () => {
  it("reads the size and format", () => {
    expect(ddsInfo(dds(512, 256, "DXT5"))).toMatchObject({
      width: 512,
      height: 256,
      format: "dxt5",
    });
    expect(ddsInfo(dds(256, 256, "DXT1"))?.format).toBe("dxt1");
  });

  it("gives a wide sheet's last mipmaps a side of at least 1", () => {
    // dds-parser halves each side to 0 (512 by 256: its tenth image is 1 by 0), which WebGL refuses, and a texture
    // missing a mipmap draws black (Ice_RuneBricks, seen 2026-10-29).
    const images = ddsInfo(dds(512, 256, "DXT5", 10))?.images ?? [];
    expect(images).toHaveLength(10);
    expect(images.at(-1)).toMatchObject({ width: 1, height: 1 });
    expect(images.at(-2)).toMatchObject({ width: 2, height: 1 });
  });

  it("counts whole blocks where a mipmap's sides are not", () => {
    const images = ddsInfo(dds(1016, 1012, "DXT5", 4))?.images ?? [];
    const top = 254 * 253 * 16;
    expect(images.slice(0, 3)).toEqual([
      { offset: 128, length: top, width: 1016, height: 1012 },
      { offset: 128 + top, length: 127 * 127 * 16, width: 508, height: 506 },
      { offset: 128 + top + 127 * 127 * 16, length: 64 * 64 * 16, width: 254, height: 253 },
    ]);
  });

  // 512 by 256 in DXT1 with all its ten images, as the core gives it with those up to 128 alone.
  it("finds the images of a file whose largest are left out", () => {
    const sizes = [512, 256, 128, 64, 32, 16, 8, 4, 2, 1].map((side) => {
      const blocks = (length: number) => Math.ceil(Math.max(length, 1) / 4);
      return blocks(side) * blocks(side / 2) * 8;
    });
    const sum = (list: number[]) => list.reduce((all, each) => all + each, 0);
    const whole = dds(512, 256, "DXT1", 10).slice(0, 128 + sum(sizes));
    const file = new Uint8Array(128 + sum(sizes.slice(2)));
    file.set(whole.subarray(0, 128));

    const info = ddsInfo(file);

    expect([isShort(file), isShort(whole)]).toEqual([true, false]);
    expect(info?.images).toHaveLength(8);
    expect(info?.images[0]).toEqual({ offset: 128, length: sizes[2], width: 128, height: 64 });
    expect(info?.images[1]?.offset).toBe(128 + (sizes[2] ?? 0));
    expect([info?.width, info?.height]).toEqual([512, 256]);
  });

  it("is null for a header that counts more images than any texture has, as in the core", () => {
    expect(ddsInfo(dds(4, 4, "DXT1", 32))).not.toBeNull();
    expect(ddsInfo(dds(4, 4, "DXT1", 33))).toBeNull();
  });

  it("is null for bytes that are not a DDS", () => {
    expect(ddsInfo(new Uint8Array([66, 76, 80, 49, 0, 0, 0, 0]))).toBeNull();
  });
});

describe("a texture whose largest images are left out", () => {
  /** The images that a card is given of one of 16 by 512 in DXT5 with its ten images, without the largest, as the core gives it. */
  function given(before?: WebGLTexture) {
    const sizes = [512, 256, 128, 64, 32, 16, 8, 4, 2, 1].map(
      (side) => Math.ceil(Math.max(side / 32, 1) / 4) * Math.ceil(side / 4) * 16,
    );
    const left = sizes.slice(1).reduce((all, each) => all + each, 0);
    const file = new Uint8Array(128 + left);
    file.set(dds(16, 512, "DXT5", 10).subarray(0, 128));
    expect(isShort(file)).toBe(true);

    const put: number[][] = [];
    const least: number[] = [];
    const calls: Record<string, (...args: number[]) => unknown> = {
      getExtension: () => ({ COMPRESSED_RGBA_S3TC_DXT5_EXT: 1 }),
      createTexture: () => ({}),
      compressedTexImage2D: (_, level = 0, _format, width = 0, height = 0) =>
        put.push([level, width, height]),
      texParameteri: (_, name, value = 0) => name === 2 && least.push(value),
    };
    const gl = new Proxy(
      { TEXTURE_MAX_LEVEL: 2 },
      { get: (own, name: string) => calls[name] ?? Reflect.get(own, name) ?? (() => null) },
    );
    makeTexture(gl as unknown as WebGL2RenderingContext, file, undefined, false, before);
    return { put, least };
  }

  it("has the others down to 16 along the longer side, however narrow it is", () => {
    const { put, least } = given();
    expect(put).toEqual([
      [0, 8, 256],
      [1, 4, 128],
      [2, 2, 64],
      [3, 1, 32],
      [4, 1, 16],
    ]);
    expect(least).toEqual([4]);
  });

  it("has all others once no larger ones are to come, or it would flicker from afar", () => {
    const { put, least } = given({} as WebGLTexture);
    expect(put.slice(3)).toEqual([
      [3, 1, 32],
      [4, 1, 16],
      [5, 1, 8],
      [6, 1, 4],
      [7, 1, 2],
      [8, 1, 1],
    ]);
    expect(least).toEqual([8]);
  });
});

describe("a texture whose file has fewer images than its header says", () => {
  // 64 by 64 in DXT5: seven images by the header.
  const file = dds(64, 64, "DXT5", 7);

  it("has those that are there, or a card shows nothing of it", () => {
    const sidesOf = (length: number) =>
      ddsInfo(file.slice(0, 128 + length))?.images.map(({ width }) => width);
    expect(sidesOf(64 * 64)).toEqual([64]);
    expect(sidesOf(64 * 64 + 32 * 32 + 5)).toEqual([64, 32]);
  });

  it("is none when not even the largest is there", () => {
    expect(ddsInfo(file.slice(0, 1000))).toBeNull();
  });
});

describe("cutPieces", () => {
  // Blocks numbered row by row, one byte each, so a piece's blocks show where they came from.
  const numbered = (count: number) => Uint8Array.from({ length: count }, (_, i) => i);

  it("gives each piece of a 4 by 4 sheet its own blocks, pieces in order", () => {
    // 16 by 16 texels: 4 by 4 blocks, a piece one block.
    const cut = cutPieces(numbered(16), 16, 16, 1, false);
    expect(Array.from(cut)).toEqual(Array.from(numbered(16)));
  });

  it("takes a piece's blocks row by row, and an 8 by 4 sheet's right half after its left", () => {
    // 64 by 32 texels: 16 by 8 blocks, a piece 2 by 2 blocks, 32 pieces.
    const cut = cutPieces(numbered(128), 64, 32, 1, true);
    expect(cut.length).toBe(128);
    expect(Array.from(cut.subarray(0, 4))).toEqual([0, 1, 16, 17]); // piece 0, top left
    expect(Array.from(cut.subarray(5 * 4, 6 * 4))).toEqual([34, 35, 50, 51]); // piece 5: column 1, row 1
    expect(Array.from(cut.subarray(16 * 4, 17 * 4))).toEqual([8, 9, 24, 25]); // piece 16: the right half's first
  });

  it("keeps each block's bytes together (DXT5 blocks are 16)", () => {
    // 16 by 16 texels of DXT5: 4 by 4 blocks of 16 bytes, block n's bytes all n.
    const blocks = new Uint8Array(16 * 16).map((_, i) => Math.floor(i / 16));
    const cut = cutPieces(blocks, 16, 16, 16, false);
    expect(Array.from(cut.subarray(5 * 16, 6 * 16))).toEqual(new Array(16).fill(5));
  });
});

describe("decodedImage", () => {
  it("decodes an ATI2 normal map as a graphics card samples it: red and green, blue 0", () => {
    const file = dds(4, 4, "ATI2");
    file.set([200, 200, 0, 0, 0, 0, 0, 0, 50, 50, 0, 0, 0, 0, 0, 0], 128);
    const image = decodedImage(file);
    expect(image?.width).toBe(4);
    expect(image?.height).toBe(4);
    expect(Array.from(image?.data ?? [])).toEqual(new Array(16).fill([200, 50, 0, 0]).flat());
  });

  it("decodes a DXT1 image", () => {
    const file = dds(4, 4, "DXT1");
    file.set([0x00, 0xf8, 0, 0, 0, 0, 0, 0], 128); // red all over
    expect(Array.from(decodedImage(file)?.data.subarray(0, 4) ?? [])).toEqual([255, 0, 0, 255]);
  });

  it("a JPEG BLP whose header says that it has no alpha is opaque, as in the core", () => {
    // One colour, 8 by 8, whose fourth part is 0.
    const jpeg = Uint8Array.from(
      atob(
        "/9j/7gAOQWRvYmUAZAAAAAAA/9sAQwACAQEBAQECAQEBAgICAgIEAwICAgIFBAQDBAYFBgYGBQYGBgcJCAYHCQcGBggLCAkKCgoKCgYICwwLCgwJCgoK/8AAFAgACAAIBEMRAE0RAFkRAEsRAP/EABYAAQEBAAAAAAAAAAAAAAAAAAkGCv/EABQQAQAAAAAAAAAAAAAAAAAAAAD/2gAOBEMATQBZAEsAAD8AE9PnAZ/3/9k=",
      ),
      (letter) => letter.charCodeAt(0),
    );
    const file = new Uint8Array(160 + jpeg.length);
    const view = new DataView(file.buffer);
    file.set(new TextEncoder().encode("BLP1"));
    // A JPEG, no alpha, 8 by 8, no other mipmaps, and where the image starts.
    for (const [at, value] of [0, 0, 8, 8, 5, 0, 160].entries())
      view.setUint32(4 + at * 4, value, true);
    view.setUint32(92, jpeg.length, true);
    file.set(jpeg, 160);
    expect([...(decodedImage(file)?.data.subarray(0, 4) ?? [])]).toEqual([240, 120, 20, 255]);
  });

  it("reads a palette BLP's alpha from each byte's lowest bits on, as the core does", () => {
    const firstAlphas = (alphaBits: number, firstByte: number) => {
      const file = new Uint8Array(156 + 1024 + 64 + 8 * alphaBits);
      const view = new DataView(file.buffer);
      file.set(new TextEncoder().encode("BLP1"));
      // A palette, the bits, 8 by 8, no other mipmaps, and where the image starts.
      for (const [at, value] of [1, alphaBits, 8, 8, 5, 0, 1180].entries())
        view.setUint32(4 + at * 4, value, true);
      view.setUint32(92, 64 + 8 * alphaBits, true);
      file[1180 + 64] = firstByte;
      return [...(decodedImage(file)?.data ?? [])].filter((_, at) => at % 4 === 3).slice(0, 8);
    };
    expect.soft(firstAlphas(8, 7)).toEqual([7, 0, 0, 0, 0, 0, 0, 0]);
    expect.soft(firstAlphas(1, 0b0000_0001)).toEqual([255, 0, 0, 0, 0, 0, 0, 0]);
    expect.soft(firstAlphas(4, 0x0f)).toEqual([255, 0, 0, 0, 0, 0, 0, 0]);
  });

  it("is null for bytes that are no image it reads", () => {
    expect(decodedImage(new Uint8Array([1, 2, 3, 4]))).toBeNull();
  });
});

describe("isClear", () => {
  /** 8 by 8 with so many images, of which these blocks cover, by where they are in the file. */
  const sheet = (kind: string, images: number, ...covering: number[]) => {
    const blocks = images > 1 ? 5 : 4;
    const bytes = dds(8, 8, kind, images).slice(0, 128 + blocks * 16);
    for (const block of covering) bytes.set([255, 255], 128 + block * 16);
    return bytes;
  };

  it("knows a texture that is see-through all over by its smallest picture", () => {
    expect(isClear(sheet("DXT5", 2))).toBe(true);
    expect(isClear(sheet("DXT5", 2, 4))).toBe(false);
    expect(isClear(sheet("DXT1", 2))).toBe(false);
    expect(isClear(new Uint8Array(4))).toBe(false);
  });

  it("tells a texture without smaller images by all of it", () => {
    expect(isClear(sheet("DXT5", 1))).toBe(true);
    for (const block of [0, 1, 2, 3]) expect(isClear(sheet("DXT5", 1, block))).toBe(false);
    // One that ends before its blocks do.
    expect(isClear(sheet("DXT5", 1).slice(0, 150))).toBe(false);
  });
});
