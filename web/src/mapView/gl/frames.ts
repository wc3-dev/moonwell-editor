/**
 * The frames of all models' animations on the card, in one texture: how their bones stand and how their layers look, a row of texels a
 * frame. With a texture each, to go on from one to the next took a quarter of a draw's time (measured 2027-01-01).
 */
import { nearest } from "./sampling.ts";
import { bindTexture } from "./uniforms.ts";

/** How many texels a row of the texture has, as a power of two. */
const acrossBits = 11;
const across = 2 ** acrossBits;
const floats = 4;

/** How many rows the texture has at first. */
const firstRows = 16;

/** Some frames in the texture: their first texel, how many texels a frame has, and how many of them there are. */
export type Frames = { first: number; texels: number; rows: number };

/**
 * `vec4 frameTexel(int at)`: a texel of the texture. What frames a shader reads it is told as `ivec3`, by `framesOf`: the first
 * texel, how many a frame has, and the last frame.
 */
export const framesGlsl = `
uniform highp sampler2D frameTexels;
vec4 frameTexel(int at) {
  return texelFetch(frameTexels, ivec2(at & ${across - 1}, at >> ${acrossBits}), 0);
}`;

/** Frames as a shader is told of them. */
export const framesOf = ({ first, texels, rows }: Frames): [number, number, number] => [
  first,
  texels,
  rows - 1,
];

export class FrameStore {
  private texture: WebGLTexture | null = null;
  /** How many rows the texture has, and how many texels are taken. */
  private rows = 0;
  private taken = 0;
  /** All there is, by where it begins, and how many of these are on the card. */
  private readonly all: { at: number; values: Float32Array }[] = [];
  private sent = 0;

  constructor(private readonly gl: WebGL2RenderingContext) {}

  /** Takes frames of so many texels in, which `send` puts on the card. */
  put(values: Float32Array, texels: number): Frames {
    const at = this.taken;
    this.all.push({ at, values });
    this.taken += values.length / floats;
    return { first: at, texels, rows: Math.max(values.length / Math.max(texels * floats, 1), 1) };
  }

  /** The texture with all that was put in it, of which it writes what is new; null while there is nothing. */
  send(): WebGLTexture | null {
    if (this.sent < this.all.length) this.write();
    return this.texture;
  }

  private write(): void {
    const { gl } = this;
    const rows = Math.max(Math.ceil(this.taken / across), 1);
    if (!this.texture || rows > this.rows) {
      gl.deleteTexture(this.texture);
      this.rows = Math.max(rows, this.rows * 2, firstRows);
      this.texture = gl.createTexture();
      bindTexture(gl, 0, this.texture);
      gl.texStorage2D(gl.TEXTURE_2D, 1, gl.RGBA32F, across, this.rows);
      nearest(gl);
      this.sent = 0;
    }
    const waiting = this.all.slice(this.sent);
    const [first] = waiting;
    this.sent = this.all.length;
    if (!first) return;
    // Whole rows: the first of them can have begun with what is there already.
    const from = Math.floor(first.at / across);
    const values = new Float32Array((rows - from) * across * floats);
    for (let index = this.all.length - 1; index >= 0; index--) {
      const each = this.all[index];
      if (!each || each.at + each.values.length / floats <= from * across) break;
      const start = (each.at - from * across) * floats;
      values.set(start < 0 ? each.values.subarray(-start) : each.values, Math.max(start, 0));
    }
    bindTexture(gl, 0, this.texture);
    gl.pixelStorei(gl.UNPACK_ALIGNMENT, 4);
    gl.texSubImage2D(gl.TEXTURE_2D, 0, 0, from, across, rows - from, gl.RGBA, gl.FLOAT, values);
  }

  dispose(): void {
    this.gl.deleteTexture(this.texture);
  }
}
