/**
 * Textures: the game's DDS files go to the graphics card still compressed where WebGL takes their
 * compression (DXT1, DXT3, DXT5 through WEBGL_compressed_texture_s3tc; ATI2, an HD normal map's two channels, through
 * EXT_texture_compression_rgtc), with the mipmaps the file holds; where the card takes none they are decoded here, and
 * so is a BLP (war3-model's decoder). dds-parser reads only those four, so an uncompressed or DX10 DDS is not drawn.
 */
import { type DdsFormat, decodeDds, parseHeaders } from "dds-parser";
import { decodeBLP, getBLPImageData } from "war3-model";

/** A DDS file's size, compression and images (the largest first). */
export type DdsInfo = {
  width: number;
  height: number;
  format: DdsFormat;
  images: { offset: number; length: number; width: number; height: number }[];
};

/** The DDS header of `bytes`; null when they are not a DDS file dds-parser can read. */
export function ddsInfo(bytes: Uint8Array): DdsInfo | null {
  if (bytes.length < 128 || String.fromCharCode(...bytes.subarray(0, 4)) !== "DDS ") return null;
  try {
    const own = bytes.buffer.slice(
      bytes.byteOffset,
      bytes.byteOffset + bytes.byteLength,
    ) as ArrayBuffer;
    const { format, shape, images } = parseHeaders(own);
    return { ...shape, format, images: imagesOf(shape, blockBytesOf(format), images.length) };
  } catch {
    return null;
  }
}

const blockBytesOf = (format: DdsFormat): number => (format === "dxt1" ? 8 : 16);

/**
 * Where a DDS holds its images, one after another from its header on. Each side is half the one before's, down to 1, and
 * each image is whole blocks of 4 by 4 texels. dds-parser has neither right: it halves the short side of a sheet that is
 * not square to 0, and counts half blocks (ICG_Structure_Rubble_V1_V3_ORM, 1016 by 1012).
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
 */
export function makeGroundTexture(
  gl: WebGL2RenderingContext,
  data: ArrayBuffer,
  srgb = false,
): WebGLTexture | null {
  const bytes = new Uint8Array(data);
  const head = String.fromCharCode(...bytes.subarray(0, 4));
  const info = head === "DDS " ? ddsInfo(bytes) : null;
  const format = info && cardFormat(gl, info.format, srgb);
  if (info && format) {
    const extended = info.width === info.height * 2;
    const layers = extended ? 32 : 16;
    const blockBytes = blockBytesOf(info.format);
    const texture = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D_ARRAY, texture);
    let levels = 0;
    for (const image of info.images) {
      const side = image.height / 4;
      if (side < 4) break;
      const cut = cutPieces(
        bytes.subarray(image.offset, image.offset + image.length),
        image.width,
        image.height,
        blockBytes,
        extended,
      );
      gl.compressedTexImage3D(gl.TEXTURE_2D_ARRAY, levels++, format, side, side, layers, 0, cut);
    }
    if (levels === 0) return null;
    gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MAX_LEVEL, levels - 1);
    arrayFilter(gl);
    return texture;
  }
  const pixels = decodedImage(data);
  if (!pixels) return null;
  const extended = pixels.width === pixels.height * 2;
  const side = pixels.height / 4;
  const cut = cutPieces(pixels.data, pixels.width, pixels.height, 4, extended, 1);
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D_ARRAY, texture);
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
  return texture;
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
 * The largest image of a DDS or of a BLP, as pixels, for a texture the graphics card cannot take compressed; null when
 * it reads as neither. An ATI2 normal map comes as a card samples one, red and green with blue 0: war3-model's HD
 * shader turns the normal round, so a full blue would light it from inside.
 */
export function decodedImage(
  data: ArrayBuffer,
): { width: number; height: number; data: Uint8Array } | null {
  const bytes = new Uint8Array(data);
  try {
    const info = ddsInfo(bytes);
    const top = info?.images[0];
    if (info && top) {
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
    if (String.fromCharCode(...bytes.subarray(0, 3)) === "BLP") {
      const top = getBLPImageData(decodeBLP(data), 0);
      return { width: top.width, height: top.height, data: new Uint8Array(top.data.buffer) };
    }
  } catch {
    return null;
  }
  return null;
}

// Mipmapped, clamped at a piece's edges, and as sharp as the card allows when the ground is seen at a slant.
function arrayFilter(gl: WebGL2RenderingContext): void {
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  sharpAslant(gl, gl.TEXTURE_2D_ARRAY);
}

// Keeps the texture bound to `target` sharp where it is seen at a slant, as the game does.
function sharpAslant(gl: WebGL2RenderingContext, target: number): void {
  const anisotropic = gl.getExtension("EXT_texture_filter_anisotropic");
  if (!anisotropic) return;
  const most = gl.getParameter(anisotropic.MAX_TEXTURE_MAX_ANISOTROPY_EXT) as number;
  gl.texParameterf(target, anisotropic.TEXTURE_MAX_ANISOTROPY_EXT, Math.min(16, most));
}

/** Whether a texture repeats past its edges either way, or stops at them. */
export type Repeats = { across: boolean; down: boolean };

/** One that stops at its edges, and one tiled across the world, as the water's. */
export const stops: Repeats = { across: false, down: false };
export const tiles: Repeats = { across: true, down: true };

/** A texture made from a file's bytes, with mipmaps; null when they cannot be read. With `srgb` it reads as linear colour. */
export function makeTexture(
  gl: WebGL2RenderingContext,
  data: ArrayBuffer,
  repeat = stops,
  srgb = false,
): WebGLTexture | null {
  const bytes = new Uint8Array(data);
  const head = String.fromCharCode(...bytes.subarray(0, 4));
  if (head === "DDS ") return ddsTexture(gl, data, repeat, srgb);
  const image = decodedImage(data);
  return image && rgbaTexture(gl, image.width, image.height, image.data, repeat, srgb);
}

/** Whether a texture's file shows nothing anywhere: a DXT5 one whose smallest picture is see-through all over. */
export function isClear(data: ArrayBuffer): boolean {
  const bytes = new Uint8Array(data);
  const text = (at: number) => String.fromCharCode(...bytes.subarray(at, at + 4));
  if (text(0) !== "DDS " || text(84) !== "DXT5") return false;
  // The last sixteen texels' alphas: two ends and where between them each lies.
  return bytes.subarray(-16, -8).every((part) => part === 0);
}

function ddsTexture(
  gl: WebGL2RenderingContext,
  data: ArrayBuffer,
  repeat: Repeats,
  srgb: boolean,
): WebGLTexture | null {
  const bytes = new Uint8Array(data);
  const info = ddsInfo(bytes);
  const top = info?.images[0];
  if (!info || !top) return null;
  const format = cardFormat(gl, info.format, srgb);
  if (format) {
    const texture = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D, texture);
    // Each image the file holds is a mipmap; the chain may stop before 1 by 1.
    let levels = 0;
    for (const image of info.images) {
      gl.compressedTexImage2D(
        gl.TEXTURE_2D,
        levels++,
        format,
        image.width,
        image.height,
        0,
        bytes.subarray(image.offset, image.offset + image.length),
      );
    }
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAX_LEVEL, levels - 1);
    filter(gl, repeat);
    return texture;
  }
  const image = decodedImage(data);
  return image && rgbaTexture(gl, image.width, image.height, image.data, repeat, srgb);
}

function rgbaTexture(
  gl: WebGL2RenderingContext,
  width: number,
  height: number,
  pixels: Uint8Array,
  repeat: Repeats,
  srgb: boolean,
): WebGLTexture {
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, texture);
  const format = srgb ? gl.SRGB8_ALPHA8 : gl.RGBA8;
  gl.texImage2D(gl.TEXTURE_2D, 0, format, width, height, 0, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
  gl.generateMipmap(gl.TEXTURE_2D);
  filter(gl, repeat);
  return texture;
}

function filter(gl: WebGL2RenderingContext, { across, down }: Repeats): void {
  const wrap = (repeats: boolean) => (repeats ? gl.REPEAT : gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, wrap(across));
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, wrap(down));
  sharpAslant(gl, gl.TEXTURE_2D);
}
