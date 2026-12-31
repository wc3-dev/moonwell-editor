/**
 * The copies of the batches on the card. What a copy is (its place, tint, team and number) only an edit changes: a batch has
 * that in a texture of its own (`CopySheet`), of which an edit writes the rows it changes. Which copies a view sees changes
 * with every move of the camera: their numbers lie in a list, one batch's after another's, that goes to the card in one write,
 * and only what of it has changed. A shader reads there which copy it draws, and by that what the copy is (`copyGlsl`).
 *
 * Buffers with the copies seen, a buffer a batch, took longer than all the rest of a picture (measured 2026-12-23): each write
 * costs the browser some 40 microseconds however little it writes, and has it look again at every draw that reads the buffer.
 */
import { type Batch, instanceFloats } from "./batches.ts";
import { floatRows, floatTexture } from "./program.ts";
import { bindTexture, type UniformsIn } from "./uniforms.ts";

/** How many copies a row of a batch's texture has, and texels of four numbers a copy. */
const copiesAcross = 256;
const copyTexels = 5;

/** How many numbers a row of a list has, and rows, but for one with more of a single batch. */
const listAcross = 1024;
const listRows = 64;

/** The texture units a batch's copies and the list are bound to, in every program that draws copies. */
export const copyUnits = { copies: 14, list: 15 };

/** The uniforms `copyGlsl` reads. */
export const copyUniforms = ["copies", "list", "listed"] as const;

/**
 * `void takeCopy()`: finds which copy is drawn, after which `copyMatrix`, `copyTint`, `copyTeam` and `copyNumber` are its own
 * (see batches.ts); for a vertex shader, below all of its attributes: Chromium's graphics process crashes, or reads others, for
 * one declared after `gl_InstanceID` is used (seen in 126 and 138, and in 148).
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

type Copies = Pick<Batch, "instances" | "count">;

const rowOf = (copy: number) => Math.floor(copy / copiesAcross);

/** The size of the texture that has so many copies. */
export const sheetSize = (count: number): { width: number; height: number } => ({
  width: Math.max(Math.min(count, copiesAcross), 1) * copyTexels,
  height: Math.max(Math.ceil(count / copiesAcross), 1),
});

/** Writes a copy as the texture has it: the rows of its matrix, its tint and number, and its team. */
function putCopy({ instances }: Copies, copy: number, texels: Float32Array, width: number): void {
  const from = copy * instanceFloats;
  const to = (rowOf(copy) * width + (copy % copiesAcross) * copyTexels) * 4;
  for (let part = 0; part < 12; part++) {
    texels[to + part] = instances[from + (part % 4) * 4 + (part >> 2)] ?? 0;
  }
  for (let part = 0; part < 3; part++) {
    texels[to + 12 + part] = instances[from + 16 + part] ?? 0;
    texels[to + 16 + part] = instances[from + 19 + part] ?? 0;
  }
  texels[to + 15] = instances[from + 22] ?? 0;
}

function texelsOf(copies: Copies): Float32Array {
  const { width, height } = sheetSize(copies.count);
  const texels = new Float32Array(width * height * 4);
  for (let copy = 0; copy < copies.count; copy++) putCopy(copies, copy, texels, width);
  return texels;
}

/** Which copies are other ones than before, in order. They are told by their bits, by which not a number is itself. */
function othersThan(before: Copies, now: Copies): number[] {
  const bitsOf = ({ instances }: Copies) =>
    new Uint32Array(instances.buffer, instances.byteOffset, instances.length);
  const [old, own] = [bitsOf(before), bitsOf(now)];
  const others: number[] = [];
  for (let copy = 0; copy < now.count; copy++) {
    const end = (copy + 1) * instanceFloats;
    let at = copy * instanceFloats;
    while (at < end && old[at] === own[at]) at++;
    if (at < end) others.push(copy);
  }
  return others;
}

/** What a batch's copies are, on the card. */
export class CopySheet {
  texture: WebGLTexture;
  readonly #gl: WebGL2RenderingContext;
  #copies: Copies;
  /** What the texture has. */
  #texels: Float32Array;

  constructor(gl: WebGL2RenderingContext, copies: Copies) {
    this.#gl = gl;
    this.#copies = copies;
    this.#texels = texelsOf(copies);
    this.texture = this.#made();
  }

  #made(): WebGLTexture {
    const { width, height } = sheetSize(this.#copies.count);
    return floatTexture(this.#gl, width, height, this.#texels, 4);
  }

  /** Takes other copies in place of those it has, and writes the rows from the first to the last that is another one. */
  take(copies: Copies): void {
    const others = othersThan(this.#copies, copies);
    const { width, height } = sheetSize(copies.count);
    this.#copies = copies;
    if (this.#texels.length !== width * height * 4) {
      this.dispose();
      this.#texels = texelsOf(copies);
      this.texture = this.#made();
      return;
    }
    const [first, last] = [others[0], others.at(-1)];
    if (first === undefined || last === undefined) return;
    for (const copy of others) putCopy(copies, copy, this.#texels, width);
    const rows = { from: rowOf(first), to: rowOf(last) };
    floatRows(this.#gl, this.texture, width, rows, this.#texels, 4);
  }

  dispose(): void {
    this.#gl.deleteTexture(this.texture);
  }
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

/** How many numbers a room for so many copies takes: a power of two, so that one left free fits another batch. */
const sizeOf = (copies: number) => 2 ** Math.ceil(Math.log2(Math.max(copies, 1)));

/** The list of the copies one kind of view sees. */
export class CopyList {
  private readonly pages: Page[] = [];
  /** The rooms given back, by how many numbers they take. */
  private readonly free = new Map<number, Pick<Room, "page" | "first">[]>();

  constructor(private readonly gl: WebGL2RenderingContext) {}

  /** Room for `count` copies, none of them seen. */
  room(count: number): Room {
    const size = sizeOf(count);
    const { page, first } = this.free.get(size)?.pop() ?? this.place(size);
    return { page, first, kept: page.numbers.subarray(first, first + count), count: 0 };
  }

  /** Takes a room back, for another batch. */
  giveBack({ page, first, kept }: Room): void {
    const size = sizeOf(kept.length);
    this.free.set(size, [...(this.free.get(size) ?? []), { page, first }]);
  }

  private place(size: number): Pick<Room, "page" | "first"> {
    const { pages } = this;
    let page = pages.at(-1);
    if (!page || page.taken + size > page.numbers.length) {
      page = this.page(Math.max(listRows, Math.ceil(size / listAcross)));
      pages.push(page);
    }
    const first = page.taken;
    page.taken += size;
    return { page, first };
  }

  private page(rows: number): Page {
    const { gl } = this;
    const texture = gl.createTexture();
    bindTexture(gl, copyUnits.list, texture);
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
      bindTexture(gl, copyUnits.list, page.texture);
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
    this.free.clear();
  }
}

/** Has the program in use draw the copies in a batch's room, for `copies` what its texture says they are. */
export function setCopies(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof copyUniforms>,
  copies: WebGLTexture,
  { page, first }: Room,
): void {
  gl.uniform1i(uniforms.listed, first);
  bindTexture(gl, copyUnits.copies, copies);
  bindTexture(gl, copyUnits.list, page.texture);
}
