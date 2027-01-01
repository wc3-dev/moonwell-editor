/**
 * The copies of the batches on the card. What a copy is (its place, tint, team and number) only an edit changes: a layer of models
 * has that for all of its batches in one texture (`CopySheet`), of which an edit writes the rows it changes. Which copies a view sees changes
 * with every move of the camera: their numbers lie in a list, one batch's after another's, that goes to the card in one write,
 * and only what of it has changed. A shader reads there which copy it draws, and by that what the copy is (`copyGlsl`).
 *
 * Buffers with the copies seen, a buffer a batch, took longer than all the rest of a picture (measured 2026-12-23): each write
 * costs the browser some 40 microseconds however little it writes, and has it look again at every draw that reads the buffer.
 */
import { type Batch, instanceFloats } from "./batches.ts";
import { floatRows, floatTexture } from "./program.ts";
import { runsOf } from "./runs.ts";
import { bindTexture, type UniformsIn } from "./uniforms.ts";

/** How many copies a row of a sheet has, and texels of four numbers a copy. */
const copiesAcross = 256;
const copyTexels = 5;

/** How many numbers a row of a list has, and rows, but for one with more of a single batch. */
const listAcross = 1024;
const listRows = 64;

/** The texture units the sheet and the list are bound to, in every program that draws copies. */
export const copyUnits = { copies: 14, list: 15 };

/** The uniforms `copyGlsl` reads. */
export const copyUniforms = ["copies", "list", "listed"] as const;

/**
 * `void takeCopy()`: finds which copy is drawn, after which `copyMatrix`, `copyTint`, `copyTeam` and `copyNumber` are its own
 * (see batches.ts); for a vertex shader that has `listed`, an `ivec2`: where its batch's copies begin in the list, and in the sheet. It
 * goes below all of the shader's attributes: Chromium's graphics process crashes, or reads others, for
 * one declared after `gl_InstanceID` is used (seen in 126 and 138, and in 148).
 */
export const copyGlsl = `
uniform highp sampler2D copies;
uniform highp usampler2D list;
mat4 copyMatrix;
vec3 copyTint;
vec3 copyTeam;
float copyNumber;
void takeCopy() {
  int place = listed.x + gl_InstanceID;
  int copy = listed.y + int(texelFetch(list, ivec2(place % ${listAcross}, place / ${listAcross}), 0).r);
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

/** How many numbers a copy has in the texture, and a row of it. */
const copyFloats = copyTexels * 4;
const rowFloats = copiesAcross * copyFloats;

/** Writes a copy as the texture has it, from `to` on: the rows of its matrix, its tint and number, and its team. */
function putCopy({ instances }: Copies, copy: number, texels: Float32Array, to: number): void {
  const from = copy * instanceFloats;
  for (let part = 0; part < 12; part++) {
    texels[to + part] = instances[from + (part % 4) * 4 + (part >> 2)] ?? 0;
  }
  for (let part = 0; part < 3; part++) {
    texels[to + 12 + part] = instances[from + 16 + part] ?? 0;
    texels[to + 16 + part] = instances[from + 19 + part] ?? 0;
  }
  texels[to + 15] = instances[from + 22] ?? 0;
}

/** Which copies are other ones than before, or new, in order. They are told by their bits, by which not a number is itself. */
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

/** A batch's place in a sheet: its first copy there, for how many there is room, and what they are. */
export type CopyPlace = { readonly first: number; readonly size: number; readonly copies: Copies };

/** What the copies of a layer's batches are, on the card: all in one texture, so that no batch need bind its own. */
export class CopySheet {
  /** Null until there is a copy to draw and `send` has run. */
  texture: WebGLTexture | null = null;
  readonly #gl: WebGL2RenderingContext;
  /** What the texture has, but for the rows that `send` is to write. */
  #texels = new Float32Array(0);
  readonly #written = new Set<number>();
  /** For how many copies room is taken, and the rooms given back, by for how many each has room. */
  #taken = 0;
  readonly #free = new Map<number, number[]>();

  constructor(gl: WebGL2RenderingContext) {
    this.#gl = gl;
  }

  /** Makes room for batches with so many copies, before they come one by one. */
  reserve(counts: readonly number[]): void {
    this.#grow(counts.reduce((all, count) => all + sizeOf(count), 0));
  }

  /** Takes a batch's copies in. */
  give(copies: Copies): CopyPlace {
    const size = sizeOf(copies.count);
    const first = this.#free.get(size)?.pop() ?? this.#room(size);
    const place = { first, size, copies };
    for (let copy = 0; copy < copies.count; copy++) this.#put(place, copy);
    return place;
  }

  /** Takes other copies of a batch in place of those it had, and gives where they are now. */
  take(before: CopyPlace, copies: Copies): CopyPlace {
    if (copies.count > before.size) {
      this.giveBack(before);
      return this.give(copies);
    }
    const place = { ...before, copies };
    for (const copy of othersThan(before.copies, copies)) this.#put(place, copy);
    return place;
  }

  /** Takes a place back, for another batch. */
  giveBack({ first, size }: CopyPlace): void {
    this.#free.set(size, [...(this.#free.get(size) ?? []), first]);
  }

  #room(size: number): number {
    const first = this.#taken;
    this.#taken += size;
    this.#grow(this.#taken);
    return first;
  }

  #put({ first, copies }: CopyPlace, copy: number): void {
    putCopy(copies, copy, this.#texels, (first + copy) * copyFloats);
    this.#written.add(rowOf(first + copy));
  }

  // Makes room for so many copies, and for some more where it had some already, so that not every edit makes the texture anew.
  #grow(copies: number): void {
    const before = this.#texels;
    if (copies * copyFloats <= before.length) return;
    const rows = Math.ceil((copies / copiesAcross) * (before.length > 0 ? 1.5 : 1));
    this.#texels = new Float32Array(rows * rowFloats);
    this.#texels.set(before);
    this.#gl.deleteTexture(this.texture);
    this.texture = null;
  }

  /** Writes to the card what is new: whole rows of it. */
  send(): void {
    if (this.#written.size === 0) return;
    const [across, texels] = [copiesAcross * copyTexels, this.#texels];
    if (!this.texture) {
      const rows = texels.length / rowFloats;
      this.texture = floatTexture(this.#gl, across, rows, texels, 4);
    } else {
      for (const rows of runsOf(this.#written)) {
        floatRows(this.#gl, this.texture, across, rows, texels, 4);
      }
    }
    this.#written.clear();
  }

  dispose(): void {
    this.#gl.deleteTexture(this.texture);
    this.texture = null;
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

/** Has the program in use draw copies of a layer's batches, for `sheet` what its texture says they are. */
export function setSheet(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof copyUniforms>,
  sheet: WebGLTexture | null,
): void {
  gl.uniform1i(uniforms.copies, copyUnits.copies);
  gl.uniform1i(uniforms.list, copyUnits.list);
  bindTexture(gl, copyUnits.copies, sheet);
}

/** Has the program in use draw the copies in a batch's room, the first of which is at `first` in the sheet. */
export function setCopies(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof copyUniforms>,
  first: number,
  room: Room,
): void {
  gl.uniform2i(uniforms.listed, room.first, first);
  bindTexture(gl, copyUnits.list, room.page.texture);
}
