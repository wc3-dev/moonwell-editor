/**
 * The environment map HD and Definitive Edition light by (the tileset's `day_ibl.dds` and `night_ibl.dds`, and
 * `water_ibl.dds` for the water): one file with two cube maps, the light the sky gives a surface by the way it faces, and the sky as a surface
 * mirrors it, a mipmap blurrier the rougher that is. The game turns the first file's cubes so that their +z points at the
 * sun, up being +y in them; the water's stay as they are (both read in the game's shaders, 3.0.1).
 */
import { vec3 } from "gl-matrix";
import { fullScreen, program } from "./program.ts";

/** The two cubes on the card, `side` pixels wide, each with `levels` mipmaps. */
export type SkyMaps = { light: WebGLTexture; mirror: WebGLTexture; side: number; levels: number };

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
  return {
    light: cube(0),
    mirror: cube(6),
    side: file.side,
    levels: file.faces[0]?.length ?? 1,
  };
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
  return { light: cube([190, 190, 205]), mirror: cube([150, 160, 180]), side: 1, levels: 1 };
}

/** Shows `share` of one cube and the rest of another, on the face whose middle lies `ahead`. */
const mixing = `#version 300 es
precision highp float;
uniform samplerCube one;
uniform samplerCube other;
uniform float share;
uniform float level;
uniform float side;
uniform vec3 across;
uniform vec3 down;
uniform vec3 ahead;
out vec4 color;
void main() {
  vec2 at = gl_FragCoord.xy / side * 2.0 - 1.0;
  vec3 way = ahead + across * at.x + down * at.y;
  color = vec4(mix(textureLod(one, way, level).rgb, textureLod(other, way, level).rgb, share), 1.0);
}`;

/** How each face of a cube lies: the way its pixels go across, the way they go down, and its middle. */
const cubeFaces = [
  { across: [0, 0, -1], down: [0, -1, 0], ahead: [1, 0, 0] },
  { across: [0, 0, 1], down: [0, -1, 0], ahead: [-1, 0, 0] },
  { across: [1, 0, 0], down: [0, 0, 1], ahead: [0, 1, 0] },
  { across: [1, 0, 0], down: [0, 0, -1], ahead: [0, -1, 0] },
  { across: [1, 0, 0], down: [0, -1, 0], ahead: [0, 0, 1] },
  { across: [-1, 0, 0], down: [0, -1, 0], ahead: [0, 0, -1] },
] as const;

/**
 * An environment map between two others, for the hours in which the day's goes over into the night's. It is drawn anew for each
 * hour, so that the shaders have only one to look at.
 */
export class MixedSky {
  readonly #gl: WebGL2RenderingContext;
  readonly #program: WebGLProgram;
  readonly #into: WebGLFramebuffer;
  /** For a draw without a mesh. */
  readonly #nothing: WebGLVertexArrayObject;
  #mixed: SkyMaps | null = null;

  constructor(gl: WebGL2RenderingContext) {
    this.#gl = gl;
    this.#program = program(gl, fullScreen, mixing);
    this.#into = gl.createFramebuffer();
    this.#nothing = gl.createVertexArray();
  }

  /** `share` of the other and the rest of the one, in linear colour. The next call draws over it. */
  of(one: SkyMaps, other: SkyMaps, share: number): SkyMaps {
    const gl = this.#gl;
    const larger = one.side < other.side ? other : one;
    const mixed = this.#fit(larger.side, larger.levels);
    const at = (name: string) => gl.getUniformLocation(this.#program, name);
    gl.useProgram(this.#program);
    gl.uniform1i(at("one"), 0);
    gl.uniform1i(at("other"), 1);
    gl.uniform1f(at("share"), share);
    gl.disable(gl.DEPTH_TEST);
    gl.disable(gl.BLEND);
    gl.bindVertexArray(this.#nothing);
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.#into);
    for (const cube of ["light", "mirror"] as const) {
      for (const [unit, sky] of [one, other].entries()) {
        gl.activeTexture(gl.TEXTURE0 + unit);
        gl.bindTexture(gl.TEXTURE_CUBE_MAP, sky[cube]);
      }
      for (let level = 0; level < mixed.levels; level++) {
        const side = Math.max(mixed.side >> level, 1);
        gl.viewport(0, 0, side, side);
        gl.uniform1f(at("level"), level);
        gl.uniform1f(at("side"), side);
        for (const [face, { across, down, ahead }] of cubeFaces.entries()) {
          gl.uniform3fv(at("across"), across);
          gl.uniform3fv(at("down"), down);
          gl.uniform3fv(at("ahead"), ahead);
          gl.framebufferTexture2D(
            gl.FRAMEBUFFER,
            gl.COLOR_ATTACHMENT0,
            gl.TEXTURE_CUBE_MAP_POSITIVE_X + face,
            mixed[cube],
            level,
          );
          gl.drawArrays(gl.TRIANGLES, 0, 3);
        }
      }
    }
    // Cube maps must not stay where another program has a flat texture.
    for (const unit of [1, 0]) {
      gl.activeTexture(gl.TEXTURE0 + unit);
      gl.bindTexture(gl.TEXTURE_CUBE_MAP, null);
    }
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.bindVertexArray(null);
    gl.enable(gl.DEPTH_TEST);
    return mixed;
  }

  dispose(): void {
    const gl = this.#gl;
    if (this.#mixed) dropSky(gl, this.#mixed);
    gl.deleteProgram(this.#program);
    gl.deleteFramebuffer(this.#into);
    gl.deleteVertexArray(this.#nothing);
  }

  #fit(side: number, levels: number): SkyMaps {
    const gl = this.#gl;
    if (this.#mixed?.side === side && this.#mixed.levels === levels) return this.#mixed;
    if (this.#mixed) dropSky(gl, this.#mixed);
    const cube = () => {
      const texture = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_CUBE_MAP, texture);
      gl.texStorage2D(gl.TEXTURE_CUBE_MAP, levels, gl.SRGB8_ALPHA8, side, side);
      gl.texParameteri(gl.TEXTURE_CUBE_MAP, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
      gl.texParameteri(gl.TEXTURE_CUBE_MAP, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      return texture;
    };
    this.#mixed = { light: cube(), mirror: cube(), side, levels };
    return this.#mixed;
  }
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
