/**
 * The environment map HD and Definitive Edition light by (the tileset's `day_ibl.dds`, and `water_ibl.dds` for the
 * water): one file with two cube maps, the light the sky gives a surface by the way it faces, and the sky as a surface
 * mirrors it, a mipmap blurrier the rougher that is. The game turns the first file's cubes so that their +z points at the
 * sun, up being +y in them; the water's stay as they are (both read in the game's shaders, 3.0.1).
 */
import { vec3 } from "gl-matrix";

/** The two cubes on the card. */
export type SkyMaps = { light: WebGLTexture; mirror: WebGLTexture };

/** Where the six faces of the first two cubes lie in an environment map's file, each its mipmaps, largest first. */
export type SkyFile = { side: number; faces: { offset: number; length: number; side: number }[][] };

/** DXGI's BC1 formats, plain and sRGB. */
const bc1 = [71, 72];

/** Reads the header of an environment map; null for another kind of file. */
export function skyFile(bytes: Uint8Array): SkyFile | null {
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  if (bytes.length < 148 || String.fromCharCode(...bytes.subarray(0, 4)) !== "DDS ") return null;
  if (String.fromCharCode(...bytes.subarray(84, 88)) !== "DX10") return null;
  const side = view.getUint32(16, true);
  const mipmaps = Math.max(view.getUint32(28, true), 1);
  if (!bc1.includes(view.getUint32(128, true)) || view.getUint32(140, true) < 2) return null;
  if (side === 0 || side > 4096 || mipmaps > 13) return null;
  const faces: SkyFile["faces"] = [];
  let offset = 148;
  for (let face = 0; face < 12; face++) {
    const levels: SkyFile["faces"][number] = [];
    for (let level = 0; level < mipmaps; level++) {
      const across = Math.max(side >> level, 1);
      const length = Math.ceil(across / 4) ** 2 * 8;
      levels.push({ offset, length, side: across });
      offset += length;
    }
    faces.push(levels);
  }
  return offset <= bytes.length ? { side, faces } : null;
}

/** An environment map's cubes; null when the file is not one or the card cannot take it. */
export function makeSky(gl: WebGL2RenderingContext, data: ArrayBuffer): SkyMaps | null {
  const bytes = new Uint8Array(data);
  const file = skyFile(bytes);
  const srgb = gl.getExtension("WEBGL_compressed_texture_s3tc_srgb");
  if (!file || !srgb) return null;
  const cube = (first: number) => {
    const texture = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_CUBE_MAP, texture);
    for (let face = 0; face < 6; face++) {
      for (const [level, image] of (file.faces[first + face] ?? []).entries()) {
        gl.compressedTexImage2D(
          gl.TEXTURE_CUBE_MAP_POSITIVE_X + face,
          level,
          srgb.COMPRESSED_SRGB_S3TC_DXT1_EXT,
          image.side,
          image.side,
          0,
          bytes.subarray(image.offset, image.offset + image.length),
        );
      }
    }
    gl.texParameteri(
      gl.TEXTURE_CUBE_MAP,
      gl.TEXTURE_MAX_LEVEL,
      (file.faces[first]?.length ?? 1) - 1,
    );
    gl.texParameteri(gl.TEXTURE_CUBE_MAP, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
    gl.texParameteri(gl.TEXTURE_CUBE_MAP, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    return texture;
  };
  return { light: cube(0), mirror: cube(6) };
}

/** Cubes of one colour, for an environment map still loading or missing. */
export function plainSky(gl: WebGL2RenderingContext): SkyMaps {
  const cube = (rgb: [number, number, number]) => {
    const texture = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_CUBE_MAP, texture);
    for (let face = 0; face < 6; face++) {
      gl.texImage2D(
        gl.TEXTURE_CUBE_MAP_POSITIVE_X + face,
        0,
        gl.SRGB8_ALPHA8,
        1,
        1,
        0,
        gl.RGBA,
        gl.UNSIGNED_BYTE,
        new Uint8Array([...rgb, 255]),
      );
    }
    gl.texParameteri(gl.TEXTURE_CUBE_MAP, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
    gl.texParameteri(gl.TEXTURE_CUBE_MAP, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
    return texture;
  };
  return { light: cube([190, 190, 205]), mirror: cube([150, 160, 180]) };
}

/** Frees the cubes. */
export function dropSky(gl: WebGL2RenderingContext, sky: SkyMaps): void {
  gl.deleteTexture(sky.light);
  gl.deleteTexture(sky.mirror);
}

/**
 * The matrix, column by column, that turns a direction on the map (z up) into one in the cubes: up +y, and +z toward the
 * sun when `toward` is given.
 */
export function skyTurn(toward: readonly [number, number, number] | null): Float32Array {
  const upright = (v: readonly [number, number, number]) => vec3.fromValues(v[0], v[2], -v[1]);
  let x = vec3.fromValues(1, 0, 0);
  let y = vec3.fromValues(0, 1, 0);
  let z = vec3.fromValues(0, 0, 1);
  if (toward) {
    z = vec3.normalize(z, upright(toward));
    x = vec3.cross(vec3.create(), [0, 1, 0], z);
    // The sun straight overhead: any way round will do.
    x = vec3.length(x) < 0.01 ? vec3.fromValues(1, 0, 0) : vec3.normalize(x, x);
    y = vec3.normalize(y, vec3.cross(vec3.create(), z, x));
  }
  const columns = [upright([1, 0, 0]), upright([0, 1, 0]), upright([0, 0, 1])];
  return Float32Array.from(
    columns.flatMap((column) => [x, y, z].map((axis) => vec3.dot(axis, column))),
  );
}
