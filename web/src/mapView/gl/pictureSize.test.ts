import { describe, expect, it } from "vitest";
import { blpSize, jpegSize } from "./pictureSize.ts";
import { decodedImage, makeGroundTexture } from "./textures.ts";

const two = (number: number) => [number >> 8, number & 0xff];

/** A part of a JPEG: its mark, and its length unless it says another. */
const part = (mark: number, data: number[], length = data.length + 2) => [
  0xff,
  mark,
  ...two(length),
  ...data,
];

const table = part(0xdb, [0, ...new Array(64).fill(1)]);
const frame = (width: number, height: number, channels = 4) =>
  part(0xc0, [
    ...[8, ...two(height), ...two(width), channels],
    ...Array.from({ length: channels }, (_, at) => [at + 1, 0x11, 0]).flat(),
  ]);

/** A JPEG of four channels that is grey all over: each 8 by 8 pixels of a channel are five bits of 0. */
function greyJpeg(width: number, height: number): Uint8Array {
  const before = [
    ...[0xff, 0xd8, ...table, ...frame(width, height)],
    ...part(0xc4, [0, 0, 0, 0, 12, ...new Array(12).fill(0), 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]),
    ...part(0xc4, [0x10, 1, ...new Array(15).fill(0), 0]),
    ...part(0xda, [4, 1, 0, 2, 0, 3, 0, 4, 0, 0, 63, 0]),
  ];
  const blocks = Math.ceil(width / 8) * Math.ceil(height / 8) * 4;
  const file = new Uint8Array(before.length + Math.ceil((blocks * 5) / 8) + 2);
  file.set(before);
  file.set([0xff, 0xd9], file.length - 2);
  return file;
}

/** A BLP with a JPEG, the first bytes of which are in the part that all its images share. */
function blp(width: number, height: number, jpeg: Uint8Array, shared = 0): Uint8Array {
  const file = new Uint8Array(160 + jpeg.length);
  const view = new DataView(file.buffer);
  file.set(new TextEncoder().encode("BLP1"));
  for (const [at, value] of [0, 0, width, height, 5, 0, 160 + shared].entries())
    view.setUint32(4 + at * 4, value, true);
  view.setUint32(92, jpeg.length - shared, true);
  view.setUint32(156, shared, true);
  file.set(jpeg, 160);
  return file;
}

describe("the size of a picture", () => {
  it("is what the JPEG of a BLP says, whatever the BLP does", () => {
    const file = blp(8, 8, greyJpeg(24, 16), 30);
    expect(blpSize(file)).toEqual({ width: 24, height: 16 });
    expect(decodedImage(file)).toMatchObject({ width: 24, height: 16 });
  });

  it("is found in a JPEG by the lengths that its decoder goes by", () => {
    const start = [0xff, 0xd8];
    const size = (...parts: number[][]) => jpegSize(new Uint8Array([...start, ...parts.flat()]));
    const large = { width: 9000, height: 8000 };
    const [hidden, text] = [frame(9000, 8000), part(0xfe, frame(8, 8))];
    expect(size(text, hidden)).toEqual(large);
    expect(size(part(0xe1, [1, 2, 3]), table, part(0xdd, [0, 9]), hidden)).toEqual(large);
    // Lengths that are not true: one that is too short, where the next part would seem to be one of text, and one too long by 1.
    const around = part(0xfe, [], 300);
    const counts = [0, around.length, ...new Array(15).fill(0), ...around];
    expect(size(part(0xc4, counts, 3), hidden)).toEqual(large);
    expect(
      size(part(0xdb, [0, ...around, ...new Array(64 - around.length).fill(1)], 3), hidden),
    ).toEqual(large);
    expect(size(part(0xfe, [1, 2], 5), hidden)).toEqual(large);
    // None that the decoder would get to.
    expect(size(frame(8, 8, 5))).toBeNull();
    expect(size([0xff, 0xda, 0, 2], hidden)).toBeNull();
    expect(size([0xff, 0xd9], hidden)).toBeNull();
    expect(size(table)).toBeNull();
    expect(jpegSize(new Uint8Array())).toBeNull();
  });
});

describe("a picture of more pixels than any of the game", () => {
  const dds = (width: number, height: number) => {
    const bytes = new Uint8Array(128 + (width * height) / 2);
    const view = new DataView(bytes.buffer);
    bytes.set(new TextEncoder().encode("DDS "));
    bytes.set(new TextEncoder().encode("DXT1"), 84);
    view.setUint32(12, height, true);
    view.setUint32(16, width, true);
    return bytes;
  };
  const tga = (width: number, height: number) => {
    const head = [0, 0, 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, width & 0xff, width >> 8, height & 0xff];
    const bytes = new Uint8Array(18 + (width / 128) * height * 2).fill(0xff);
    bytes.set([...head, height >> 8, 8, 0]);
    return bytes;
  };
  const palette = (width: number, height: number) => {
    const bytes = new Uint8Array(1180 + width * height);
    const view = new DataView(bytes.buffer);
    bytes.set(new TextEncoder().encode("BLP1"));
    for (const [at, value] of [1, 0, width, height, 5, 0, 1180].entries())
      view.setUint32(4 + at * 4, value, true);
    view.setUint32(92, width * height, true);
    return bytes;
  };

  it.each([
    ["JPEG", (width: number, height: number) => blp(8, 8, greyJpeg(width, height))],
    ["DDS", dds],
    ["TGA", tga],
    ["palette", palette],
  ])("is not decoded from a %s", (_, file) => {
    expect(decodedImage(file(4096, 16))).toMatchObject({ width: 4096, height: 16 });
    expect(decodedImage(file(4096, 4104))).toBeNull();
  });

  it("is no ground either, though the card takes its file as it is", () => {
    const gl = {
      getExtension: () => ({ COMPRESSED_RGBA_S3TC_DXT1_EXT: 1 }),
    } as unknown as WebGL2RenderingContext;
    const damaged = dds(16, 16);
    new DataView(damaged.buffer).setUint32(12, 1 << 20, true);
    new DataView(damaged.buffer).setUint32(16, 1 << 20, true);
    expect(makeGroundTexture(gl, damaged)).toBeNull();
  });
});
