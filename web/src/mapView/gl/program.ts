/** Small WebGL2 helpers the layers share. */
import { blendsLight, forCanvas } from "./canvas.ts";

/** The vertex shader of a pass over the whole picture: three vertices of no buffer. */
export const fullScreen = `#version 300 es
void main() {
  gl_Position = vec4(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0, 0.0, 1.0);
}`;

/** The two sources of a shader program. */
export type Shaders = readonly [vertex: string, fragment: string];

/** Those of every program there is. */
const every: Shaders[] = [];

/** Names the sources of a program, so that `startPrograms` knows of it. */
export function shaders(vertex: string, fragment: string): Shaders {
  const made = [vertex, fragment] as const;
  every.push(made);
  return made;
}

/** A program, whose shaders are kept until it is known that they compile. */
type Started = { program: WebGLProgram; shaders: WebGLShader[]; checked: boolean };

/** The programs of each context, by the sources that the card was given. */
const programs = new WeakMap<WebGL2RenderingContext, Map<string, Started>>();

// Has the card make a program, and does not wait for it.
function started(gl: WebGL2RenderingContext, sources: Shaders, light: boolean): Started {
  const known = programs.get(gl) ?? new Map<string, Started>();
  programs.set(gl, known);
  const [vertex = "", fragment = ""] = sources.map((source) => forCanvas(source, light));
  const before = known.get(vertex + fragment);
  if (before) return before;
  const program = gl.createProgram();
  const compiled = [
    [gl.VERTEX_SHADER, vertex],
    [gl.FRAGMENT_SHADER, fragment],
  ] as const;
  const shaders = compiled.map(([type, source]) => {
    const shader = gl.createShader(type);
    if (!shader) throw new Error("No shader");
    gl.shaderSource(shader, source);
    gl.compileShader(shader);
    gl.attachShader(program, shader);
    return shader;
  });
  gl.linkProgram(program);
  const made = { program, shaders, checked: false };
  known.set(vertex + fragment, made);
  return made;
}

/**
 * Has the card make every program there is ahead of what draws with them, for a context that blends in linear light or not. It
 * makes many at a time, and can take seconds for them all where it has not made them before.
 */
export function startPrograms(gl: WebGL2RenderingContext, light: boolean): void {
  for (const sources of every) started(gl, sources, light);
}

/** Forgets the programs of a context that is lost, and they with it. */
export function forgetPrograms(gl: WebGL2RenderingContext): void {
  programs.delete(gl);
}

/**
 * The shader program of two sources, which is the same for all that draw with it on a context, and stays as long as that; throws
 * with the compiler's log when one of them does not compile.
 */
export function program(gl: WebGL2RenderingContext, sources: Shaders): WebGLProgram {
  const made = started(gl, sources, blendsLight(gl));
  if (made.checked) return made.program;
  if (!gl.getProgramParameter(made.program, gl.LINK_STATUS)) {
    const logs = made.shaders.map((shader) => gl.getShaderInfoLog(shader));
    throw new Error([...logs, gl.getProgramInfoLog(made.program)].filter(Boolean).join("\n"));
  }
  for (const shader of made.shaders) gl.deleteShader(shader);
  made.checked = true;
  return made.program;
}

// A float texture's format on the card and in memory, by its channels.
function floatFormat(gl: WebGL2RenderingContext, channels: 1 | 2 | 3 | 4): [number, number] {
  if (channels === 1) return [gl.R32F, gl.RED];
  if (channels === 4) return [gl.RGBA32F, gl.RGBA];
  return channels === 2 ? [gl.RG32F, gl.RG] : [gl.RGB32F, gl.RGB];
}

/** A float texture of `channels` numbers a texel, read with texelFetch (no filtering). */
export function floatTexture(
  gl: WebGL2RenderingContext,
  width: number,
  height: number,
  values: Float32Array,
  channels: 1 | 2 | 3 | 4 = 1,
): WebGLTexture {
  const texture = gl.createTexture();
  const [inside, format] = floatFormat(gl, channels);
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  gl.texImage2D(gl.TEXTURE_2D, 0, inside, width, height, 0, format, gl.FLOAT, values);
  nearest(gl);
  return texture;
}

/** Writes some rows of a float texture `width` texels across, both ends in them, from all of its numbers. */
export function floatRows(
  gl: WebGL2RenderingContext,
  texture: WebGLTexture,
  width: number,
  { from, to }: { from: number; to: number },
  values: Float32Array,
  channels: 1 | 2 | 3 | 4 = 1,
): void {
  const [, format] = floatFormat(gl, channels);
  const start = from * width * channels;
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  gl.texSubImage2D(
    gl.TEXTURE_2D,
    0,
    0,
    from,
    width,
    to - from + 1,
    format,
    gl.FLOAT,
    values,
    start,
  );
}

/** A two-channel texture of bytes read as 0 to 1 and blended between texels (two soft masks). */
export function maskTexture(
  gl: WebGL2RenderingContext,
  width: number,
  height: number,
  values: Uint8Array,
): WebGLTexture {
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  // A map without tiles has one empty cell.
  const [across, down] = [Math.max(width, 1), Math.max(height, 1)];
  const bytes = values.length > 0 ? values : new Uint8Array(2);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RG8, across, down, 0, gl.RG, gl.UNSIGNED_BYTE, bytes);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
  return texture;
}

/** A texture of whole numbers, `channels` bytes a texel (1 or 4), read with texelFetch. */
export function byteTexture(
  gl: WebGL2RenderingContext,
  width: number,
  height: number,
  channels: 1 | 4,
  values: Uint8Array,
): WebGLTexture {
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  if (channels === 1) {
    gl.texImage2D(
      gl.TEXTURE_2D,
      0,
      gl.R8UI,
      width,
      height,
      0,
      gl.RED_INTEGER,
      gl.UNSIGNED_BYTE,
      values,
    );
  } else {
    gl.texImage2D(
      gl.TEXTURE_2D,
      0,
      gl.RGBA8UI,
      width,
      height,
      0,
      gl.RGBA_INTEGER,
      gl.UNSIGNED_BYTE,
      values,
    );
  }
  nearest(gl);
  return texture;
}

/** A texture of whole numbers up to 65535, four a texel, read with texelFetch. */
export function numberTexture(
  gl: WebGL2RenderingContext,
  width: number,
  height: number,
  values: Uint16Array,
): WebGLTexture {
  const texture = gl.createTexture();
  const [inside, format, type] = [gl.RGBA16UI, gl.RGBA_INTEGER, gl.UNSIGNED_SHORT];
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  gl.texImage2D(gl.TEXTURE_2D, 0, inside, width, height, 0, format, type, values);
  nearest(gl);
  return texture;
}

/** A 1 by 1 texture of one colour, for a texture still loading or missing. */
export function plainTexture(
  gl: WebGL2RenderingContext,
  rgba: [number, number, number, number],
): WebGLTexture {
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.texImage2D(
    gl.TEXTURE_2D,
    0,
    gl.RGBA,
    1,
    1,
    0,
    gl.RGBA,
    gl.UNSIGNED_BYTE,
    new Uint8Array(rgba),
  );
  nearest(gl);
  return texture;
}

function nearest(gl: WebGL2RenderingContext): void {
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
}
