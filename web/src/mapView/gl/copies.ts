/**
 * The copies of the batches on the card. What a copy is (its place, tint, team and number) does not change: a batch has that
 * in a texture of its own, written once. Which copies a view sees changes with every move of the camera: their numbers lie in
 * a list, one batch's after another's, that goes to the card in one write, and only what of it has changed. A shader reads
 * there which copy it draws, and by that what the copy is (`copyGlsl`).
 *
 * Buffers with the copies seen, a buffer a batch, took longer than all the rest of a picture (measured 2026-12-23): each write
 * costs the browser some 40 microseconds however little it writes, and has it look again at every draw that reads the buffer.
 */
import { type Batch, instanceFloats } from "./batches.ts";
import { floatTexture } from "./program.ts";

/** How many copies a row of a batch's texture has, and texels of four numbers a copy. */
const copiesAcross = 256;
const copyTexels = 5;

/** How many numbers a row of a list has, and rows, but for one with more of a single batch. */
const listAcross = 1024;
const listRows = 64;

/** The texture units a batch's copies and the list are bound to, in every program that draws copies. */
export const copyUnits = { copies: 14, list: 15 };

/** The uniforms `copyGlsl` reads. */
export const copyUniforms = ["copies", "list", "listed"];

/**
 * `void takeCopy()`: finds which copy is drawn, after which `copyMatrix`, `copyTint`, `copyTeam` and `copyNumber` are its own
 * (see batches.ts); for a vertex shader.
 */
export const copyGlsl = `
uniform highp sampler2D copies;
uniform highp usampler2D list;
uniform int listed; // where its batch's copies begin there
mat4 copyMatrix;
vec3 copyTint;
vec3 copyTeam;
float copyNumber;
void takeCopy() {
  int place = listed + gl_InstanceID;
  int copy = int(texelFetch(list, ivec2(place % ${listAcross}, place / ${listAcross}), 0).r);
  ivec2 at = ivec2(copy % ${copiesAcross} * ${copyTexels}, copy / ${copiesAcross});
  copyMatrix = transpose(mat4(texelFetch(copies, at, 0), texelFetch(copies, at + ivec2(1, 0), 0),
    texelFetch(copies, at + ivec2(2, 0), 0), vec4(0.0, 0.0, 0.0, 1.0)));
  vec4 tinted = texelFetch(copies, at + ivec2(3, 0), 0);
  copyTint = tinted.rgb;
  copyNumber = tinted.a;
  copyTeam = texelFetch(copies, at + ivec2(4, 0), 0).rgb;
}`;

/** A batch's copies as the texture has them: the rows of each one's matrix, its tint and number, and its team. */
export function copyTexelsOf({ instances, count }: Pick<Batch, "instances" | "count">): {
  width: number;
  height: number;
  texels: Float32Array;
} {
  const width = Math.max(Math.min(count, copiesAcross), 1) * copyTexels;
  const height = Math.max(Math.ceil(count / copiesAcross), 1);
  const texels = new Float32Array(width * height * 4);
  for (let copy = 0; copy < count; copy++) {
    const from = copy * instanceFloats;
    const row = Math.floor(copy / copiesAcross);
    const to = (row * width + (copy % copiesAcross) * copyTexels) * 4;
    for (let part = 0; part < 12; part++) {
      texels[to + part] = instances[from + (part % 4) * 4 + (part >> 2)] ?? 0;
    }
    for (let part = 0; part < 3; part++) {
      texels[to + 12 + part] = instances[from + 16 + part] ?? 0;
      texels[to + 16 + part] = instances[from + 19 + part] ?? 0;
    }
    texels[to + 15] = instances[from + 22] ?? 0;
  }
  return { width, height, texels };
}

/** The texture of a batch's copies. */
export function copiesTexture(gl: WebGL2RenderingContext, batch: Batch): WebGLTexture {
  const { width, height, texels } = copyTexelsOf(batch);
  return floatTexture(gl, width, height, texels, 4);
}

type Page = {
  texture: WebGLTexture;
  /** What is on the card, but for the numbers from `from` to before `to`, which `send` writes. */
  numbers: Uint32Array;
  from: number;
  to: number;
  /** How many numbers its rooms have taken. */
  taken: number;
};

/** A batch's place in a list. */
export type Room = {
  readonly page: Page;
  /** The first of the page's numbers that is its own. */
  readonly first: number;
  /** Which of its batch's copies are seen, in order, and how many. */
  readonly kept: Uint32Array;
  count: number;
};

/** The list of the copies one kind of view sees. */
export class CopyList {
  private readonly pages: Page[] = [];

  constructor(private readonly gl: WebGL2RenderingContext) {}

  /** Room for `count` copies, none of them seen. */
  room(count: number): Room {
    const { pages } = this;
    let page = pages.at(-1);
    if (!page || page.taken + count > page.numbers.length) {
      page = this.page(Math.max(listRows, Math.ceil(count / listAcross)));
      pages.push(page);
    }
    const first = page.taken;
    page.taken += count;
    return { page, first, kept: page.numbers.subarray(first, first + count), count: 0 };
  }

  private page(rows: number): Page {
    const { gl } = this;
    const texture = gl.createTexture();
    gl.activeTexture(gl.TEXTURE0 + copyUnits.list);
    gl.bindTexture(gl.TEXTURE_2D, texture);
    gl.texStorage2D(gl.TEXTURE_2D, 1, gl.R32UI, listAcross, rows);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
    gl.activeTexture(gl.TEXTURE0);
    const numbers = new Uint32Array(listAcross * rows);
    return { texture, numbers, from: numbers.length, to: 0, taken: 0 };
  }

  /** Has the first `count` of `kept` be the copies seen of a room's batch. */
  fill(room: Room, kept: Uint32Array, count: number): void {
    const { page, first } = room;
    for (let place = 0; place < count; place++) {
      const copy = kept[place] ?? 0;
      if (room.kept[place] === copy) continue;
      room.kept[place] = copy;
      page.from = Math.min(page.from, first + place);
      page.to = Math.max(page.to, first + place + 1);
    }
    room.count = count;
  }

  /** Writes to the card what changed: whole rows of it. */
  send(): void {
    const { gl } = this;
    for (const page of this.pages) {
      if (page.to <= page.from) continue;
      const row = Math.floor(page.from / listAcross);
      const rows = Math.ceil(page.to / listAcross) - row;
      gl.activeTexture(gl.TEXTURE0 + copyUnits.list);
      gl.bindTexture(gl.TEXTURE_2D, page.texture);
      gl.pixelStorei(gl.UNPACK_ALIGNMENT, 4);
      gl.texSubImage2D(
        gl.TEXTURE_2D,
        0,
        0,
        row,
        listAcross,
        rows,
        gl.RED_INTEGER,
        gl.UNSIGNED_INT,
        page.numbers,
        row * listAcross,
      );
      page.from = page.numbers.length;
      page.to = 0;
    }
  }

  /** Drops all rooms. */
  clear(): void {
    for (const { texture } of this.pages) this.gl.deleteTexture(texture);
    this.pages.length = 0;
  }
}

/** Has the program in use draw the copies in a batch's room, for `copies` what its texture says they are. */
export function setCopies(
  gl: WebGL2RenderingContext,
  uniforms: Record<string, WebGLUniformLocation | null>,
  copies: WebGLTexture,
  { page, first }: Room,
): void {
  gl.uniform1i(uniforms.listed ?? null, first);
  gl.activeTexture(gl.TEXTURE0 + copyUnits.copies);
  gl.bindTexture(gl.TEXTURE_2D, copies);
  gl.activeTexture(gl.TEXTURE0 + copyUnits.list);
  gl.bindTexture(gl.TEXTURE_2D, page.texture);
}
