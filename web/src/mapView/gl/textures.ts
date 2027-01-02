/**
 * Textures: the game's DDS files go to the graphics card still compressed where WebGL takes their
 * compression (DXT1, DXT3, DXT5 through WEBGL_compressed_texture_s3tc; ATI2, an HD normal map's two channels, through
 * EXT_texture_compression_rgtc), with the mipmaps the file holds; where the card takes none they are decoded here, and
 * so are a BLP (war3-model's decoder) and a TGA. dds-parser decodes only those four, so an uncompressed or DX10 DDS is not drawn.
 */
import { type DdsFormat, decodeDds } from "dds-parser";
import { blp, decodeBLP, getBLPImageData } from "war3-model";
import { blpSize, isTooLarge } from "./pictureSize.ts";
import { decodedTga } from "./tga.ts";

/** The textures that were dropped. The card says of none that it is gone without waiting for all it has been given to do. */
const dropped = new WeakSet<WebGLTexture>();

/** Frees a texture. What is to come of its file yet is not put into it any more. */
export function dropTexture(gl: WebGL2RenderingContext, texture: WebGLTexture | null): void {
  if (!texture) return;
  dropped.add(texture);
  gl.deleteTexture(texture);
}

export const isDropped = (texture: WebGLTexture): boolean => dropped.has(texture);

/** A DDS file's size, compression and images (the largest first), and whether the largest of them were left out of it. */
export type DdsInfo = {
  width: number;
  height: number;
  format: DdsFormat;
  images: { offset: number; length: number; width: number; height: number }[];
  short: boolean;
};

/** The four letters at a place in a file. */
const lettersAt = (bytes: Uint8Array, at: number): string =>
  String.fromCharCode(...bytes.subarray(at, at + 4));

/** The compressions that are read, by their letters in a DDS's header. */
const formats: Record<string, DdsFormat> = {
  DXT1: "dxt1",
  DXT3: "dxt3",
  DXT5: "dxt5",
  ATI2: "ati2",
};

/** How many images a texture has at most: not even the largest has more, so a file that says so is damaged, as the core has it. */
const mostImages = 32;

/** The DDS header of `bytes`; null when they are not a DDS file of a compression that is read. */
export function ddsInfo(bytes: Uint8Array): DdsInfo | null {
  if (bytes.length < 128 || lettersAt(bytes, 0) !== "DDS ") return null;
  const format = formats[lettersAt(bytes, 84)];
  if (!format) return null;
  const view = new DataView(bytes.buffer, bytes.byteOffset, 128);
  const [height, width] = [view.getUint32(12, true), view.getUint32(16, true)];
  const mipmapped = (view.getUint32(8, true) & 0x20000) !== 0;
  const count = mipmapped ? Math.max(view.getUint32(28, true), 1) : 1;
  if (count > mostImages) return null;
  const images = imagesOf({ width, height }, blockBytesOf(format), count);
  const { offset, length } = images.at(-1) as DdsInfo["images"][number];
  // The core leaves out the largest, and the others move up (`side` of its files): the file is as much shorter.
  const missing = offset + length - bytes.length;
  const first = images.findIndex((image) => image.offset - 128 === missing);
  if (first <= 0) {
    // One whose header counts more than it has, as one that was cut off: a card shows nothing of it unless the others are left out.
    const whole = images.filter((image) => image.offset + image.length <= bytes.length);
    return whole.length > 0 ? { width, height, format, images: whole, short: false } : null;
  }
  const kept = images.slice(first).map((image) => ({ ...image, offset: image.offset - missing }));
  return { width, height, format, images: kept, short: true };
}

/** Whether a file is a texture without its largest images. */
export const isShort = (bytes: Uint8Array): boolean => ddsInfo(bytes)?.short ?? false;

const blockBytesOf = (format: DdsFormat): number => (format === "dxt1" ? 8 : 16);

/**
 * Where a DDS holds its images, one after another from its header on. Each side is half the one before's, down to 1, and
 * each image is whole blocks of 4 by 4 texels (ICG_Structure_Rubble_V1_V3_ORM is 1016 by 1012).
 */
function imagesOf(
  { width, height }: { width: number; height: number },
  blockBytes: number,
  count: number,
): DdsInfo["images"] {
  let offset = 128;
  return Array.from({ length: count }, (_, level) => {
    const [across, down] = [Math.max(width >> level, 1), Math.max(height >> level, 1)];
    const length = Math.ceil(across / 4) * Math.ceil(down / 4) * blockBytes;
    const image = { offset, length, width: across, height: down };
    offset += length;
    return image;
  });
}

/**
 * The pieces of one image of a ground texture's sheet, each piece's blocks in a run of its own, pieces in order (0 to 15
 * across the left 4 by 4 grid row by row from the top left, 16 to 31 the right half of an 8 by 4 sheet): the layers of a
 * texture array, so a tile's piece cannot borrow its neighbours' texels at its edges or in smaller mipmaps (the seams
 * between tiles, mdlsvensson 2026-10-29). A block is `blockSize` texels square (4 for DXT, 1 for decoded pixels) and
 * `blockBytes` long; a piece must be at least a block.
 */
export function cutPieces(
  image: Uint8Array,
  width: number,
  height: number,
  blockBytes: number,
  extended: boolean,
  blockSize = 4,
): Uint8Array {
  const columns = extended ? 8 : 4;
  const pieces = columns * 4;
  const side = Math.max(1, height / 4 / blockSize);
  const perRow = Math.max(1, width / blockSize);
  const run = side * blockBytes;
  const out = new Uint8Array(pieces * side * run);
  let at = 0;
  for (let piece = 0; piece < pieces; piece++) {
    const column = (piece >= 16 ? 4 : 0) + ((piece % 16) % 4);
    const row = Math.floor((piece % 16) / 4);
    for (let line = 0; line < side; line++) {
      const from = ((row * side + line) * perRow + column * side) * blockBytes;
      out.set(image.subarray(from, from + run), at);
      at += run;
    }
  }
  return out;
}

/**
 * The card's own format for a DDS's compression; undefined when it has none. With `srgb` the card makes the colours
 * linear as it reads them, before it blends texels.
 */
function cardFormat(
  gl: WebGL2RenderingContext,
  format: DdsFormat,
  srgb: boolean,
): number | undefined {
  const rgtc = gl.getExtension("EXT_texture_compression_rgtc");
  if (format === "ati2") return rgtc?.COMPRESSED_RED_GREEN_RGTC2_EXT;
  if (srgb) {
    const s3tc = gl.getExtension("WEBGL_compressed_texture_s3tc_srgb");
    return {
      dxt1: s3tc?.COMPRESSED_SRGB_ALPHA_S3TC_DXT1_EXT,
      dxt3: s3tc?.COMPRESSED_SRGB_ALPHA_S3TC_DXT3_EXT,
      dxt5: s3tc?.COMPRESSED_SRGB_ALPHA_S3TC_DXT5_EXT,
    }[format];
  }
  const s3tc = gl.getExtension("WEBGL_compressed_texture_s3tc");
  return {
    dxt1: s3tc?.COMPRESSED_RGBA_S3TC_DXT1_EXT,
    dxt3: s3tc?.COMPRESSED_RGBA_S3TC_DXT3_EXT,
    dxt5: s3tc?.COMPRESSED_RGBA_S3TC_DXT5_EXT,
  }[format];
}

/**
 * A ground texture as a texture array of its pieces (see `cutPieces`), with mipmaps: a DDS's own mipmaps still
 * compressed, down to the last whose pieces are a block; a texture WebGL cannot take compressed decoded, its mipmaps
 * made. With `srgb` it reads as linear colour. Null when the bytes cannot be read.
 * @param texture The one it was made before of a file without the largest images.
 */
export function makeGroundTexture(
  gl: WebGL2RenderingContext,
  bytes: Uint8Array,
  srgb = false,
  texture?: WebGLTexture,
): WebGLTexture | null {
  const info = ddsInfo(bytes);
  const format = info && cardFormat(gl, info.format, srgb);
  // Its pieces take as much memory as the header says, whatever is in the file.
  if (info && isTooLarge(info)) return null;
  if (info && format) {
    const extended = info.width === info.height * 2;
    const layers = extended ? 32 : 16;
    const blockBytes = blockBytesOf(info.format);
    // Down to the last whose pieces are a block.
    const images = info.images.filter(({ height }) => height >= 16);
    if (images.length === 0) return null;
    const target = gl.TEXTURE_2D_ARRAY;
    const made = texture ?? gl.createTexture();
    gl.bindTexture(target, made);
    for (const [level, { offset, length, width, height }] of images.entries()) {
      const side = height / 4;
      const image = bytes.subarray(offset, offset + length);
      const cut = cutPieces(image, width, height, blockBytes, extended);
      gl.compressedTexImage3D(target, level, format, side, side, layers, 0, cut);
    }
    gl.texParameteri(target, gl.TEXTURE_MAX_LEVEL, images.length - 1);
    arrayFilter(gl);
    return made;
  }
  const pixels = decodedImage(bytes);
  if (!pixels) return null;
  const extended = pixels.width === pixels.height * 2;
  const side = pixels.height / 4;
  const cut = cutPieces(pixels.data, pixels.width, pixels.height, 4, extended, 1);
  const made = texture ?? gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D_ARRAY, made);
  gl.texImage3D(
    gl.TEXTURE_2D_ARRAY,
    0,
    srgb ? gl.SRGB8_ALPHA8 : gl.RGBA8,
    side,
    side,
    extended ? 32 : 16,
    0,
    gl.RGBA,
    gl.UNSIGNED_BYTE,
    cut,
  );
  gl.generateMipmap(gl.TEXTURE_2D_ARRAY);
  arrayFilter(gl);
  return made;
}

/** A texture array of one texel in one layer, for a ground texture still loading or missing. */
export function plainArray(
  gl: WebGL2RenderingContext,
  rgba: [number, number, number, number],
): WebGLTexture {
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D_ARRAY, texture);
  gl.texImage3D(
    gl.TEXTURE_2D_ARRAY,
    0,
    gl.RGBA,
    1,
    1,
    1,
    0,
    gl.RGBA,
    gl.UNSIGNED_BYTE,
    new Uint8Array(rgba),
  );
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
  return texture;
}

/**
 * The largest image of a DDS, a BLP or a TGA, as pixels, for a texture the graphics card cannot take compressed; null when
 * it reads as none of them or is too large (`isTooLarge`). An ATI2 normal map comes as a card samples one, red and green
 * with blue 0: war3-model's HD shader turns the normal round, so a full blue would light it from inside.
 */
export function decodedImage(
  bytes: Uint8Array,
): { width: number; height: number; data: Uint8Array } | null {
  try {
    const info = ddsInfo(bytes);
    const top = info?.images[0];
    if (info && top) {
      if (isTooLarge(top)) return null;
      const pixels = new Uint8Array(
        decodeDds(
          bytes.subarray(top.offset, top.offset + top.length),
          info.format,
          top.width,
          top.height,
        ).buffer,
      );
      return { width: top.width, height: top.height, data: pixels };
    }
    if (lettersAt(bytes, 0).startsWith("BLP")) {
      const size = blpSize(bytes);
      if (!size || isTooLarge(size)) return null;
      const file = decodeBLP(bytes.slice().buffer);
      const { width, height, data } = getBLPImageData(file, 0);
      const pixels = new Uint8Array(data.buffer);
      putAlphas(file, pixels);
      return { width, height, data: pixels };
    }
    return decodedTga(bytes);
  } catch {
    return null;
  }
}

// Puts right the alphas that war3-model reads another way than the core. A JPEG's fourth channel means nothing where the header
// says that there is no alpha. Of a palette's alphas of 1 or 4 bits, the first pixel's is in the lowest bits of a byte.
function putAlphas({ content, alphaBits, mipmaps, data }: blp.BLPImage, pixels: Uint8Array): void {
  const count = pixels.length / 4;
  if (content === blp.BLPContent.JPEG) {
    if (alphaBits === 0) for (let at = 0; at < count; at++) pixels[at * 4 + 3] = 255;
    return;
  }
  if (alphaBits !== 1 && alphaBits !== 4) return;
  // They follow the numbers of the pixels' colours, a byte each.
  const alphas = new Uint8Array(data, (mipmaps[0]?.offset ?? 0) + count);
  const most = (1 << alphaBits) - 1;
  for (let at = 0; at < count; at++) {
    const bit = at * alphaBits;
    pixels[at * 4 + 3] = ((((alphas[bit >> 3] ?? 0) >> (bit & 7)) & most) * 255) / most;
  }
}

// Mipmapped, clamped at a piece's edges, and as sharp as the card allows when the ground is seen at a slant.
function arrayFilter(gl: WebGL2RenderingContext): void {
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  sharpAslant(gl, gl.TEXTURE_2D_ARRAY);
}

/** How sharp a card keeps what is seen at a slant. To ask it waits for all it has been given to do, so it is asked once. */
const sharpest = new WeakMap<WebGL2RenderingContext, number>();

// Keeps the texture bound to `target` sharp where it is seen at a slant, as the game does.
function sharpAslant(gl: WebGL2RenderingContext, target: number): void {
  const anisotropic = gl.getExtension("EXT_texture_filter_anisotropic");
  if (!anisotropic) return;
  let most = sharpest.get(gl);
  if (most === undefined) {
    most = Math.min(16, gl.getParameter(anisotropic.MAX_TEXTURE_MAX_ANISOTROPY_EXT) as number);
    sharpest.set(gl, most);
  }
  gl.texParameterf(target, anisotropic.TEXTURE_MAX_ANISOTROPY_EXT, most);
}

/** Whether a texture repeats past its edges either way, or stops at them. */
export type Repeats = { across: boolean; down: boolean };

/** One that stops at its edges, and one tiled across the world, as the water's. */
export const stops: Repeats = { across: false, down: false };
export const tiles: Repeats = { across: true, down: true };

/**
 * A texture made from a file's bytes, with mipmaps; null when they cannot be read. With `srgb` it reads as linear colour.
 * @param texture The one it was made before of a file without the largest images.
 */
export function makeTexture(
  gl: WebGL2RenderingContext,
  bytes: Uint8Array,
  repeat = stops,
  srgb = false,
  texture?: WebGLTexture,
): WebGLTexture | null {
  const info = ddsInfo(bytes);
  const format = info && cardFormat(gl, info.format, srgb);
  const image = format ? null : decodedImage(bytes);
  if (!format && !image) return null;
  const made = texture ?? gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, made);
  // Nothing comes after what goes into one that is there already.
  if (info && format) putDds(gl, bytes, texture ? { ...info, short: false } : info, format);
  else if (image) putPixels(gl, image, srgb);
  filter(gl, repeat);
  return made;
}

/** Whether a texture's file shows nothing anywhere: a DXT5 one whose smallest picture is see-through all over. */
export function isClear(bytes: Uint8Array): boolean {
  const info = ddsInfo(bytes);
  const smallest = info?.images.at(-1);
  if (info?.format !== "dxt5" || !smallest) return false;
  // Each block's first half is its sixteen texels' alphas: two ends and where between them each lies.
  const { offset, length } = smallest;
  for (let block = offset; block < offset + length; block += 16) {
    for (let at = block; at < block + 8; at++) if (bytes[at] !== 0) return false;
  }
  return true;
}

/** One whose largest images are yet to come has none smaller than this until then: each takes the card as long as a larger one. */
const leastSide = 16;

// Each image the file holds is a mipmap of the texture bound; the chain may stop before 1 by 1. They go there one by one: with
// room made for all of them at once (texStorage2D) it took twice as long (measured 2026-12-26).
function putDds(
  gl: WebGL2RenderingContext,
  bytes: Uint8Array,
  { images, short }: DdsInfo,
  format: number,
): void {
  const fits = ({ width, height }: { width: number; height: number }) =>
    Math.max(width, height) >= leastSide;
  const put = short ? images.filter(fits) : images;
  for (const [level, { offset, length, width, height }] of put.entries()) {
    const image = bytes.subarray(offset, offset + length);
    gl.compressedTexImage2D(gl.TEXTURE_2D, level, format, width, height, 0, image);
  }
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAX_LEVEL, put.length - 1);
}

function putPixels(
  gl: WebGL2RenderingContext,
  { width, height, data }: { width: number; height: number; data: Uint8Array },
  srgb: boolean,
): void {
  const format = srgb ? gl.SRGB8_ALPHA8 : gl.RGBA8;
  gl.texImage2D(gl.TEXTURE_2D, 0, format, width, height, 0, gl.RGBA, gl.UNSIGNED_BYTE, data);
  gl.generateMipmap(gl.TEXTURE_2D);
}

function filter(gl: WebGL2RenderingContext, { across, down }: Repeats): void {
  const wrap = (repeats: boolean) => (repeats ? gl.REPEAT : gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, wrap(across));
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, wrap(down));
  sharpAslant(gl, gl.TEXTURE_2D);
}
