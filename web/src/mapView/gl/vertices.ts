/**
 * The vertices of all models on the card, in one vertex array: to go on to the next model's own was a third of what a draw cost, more
 * than to go on to its textures (measured 2027-01-01). What of it is new goes to the card in one write before the next picture.
 */
import type { MapGeoset } from "../model/model.ts";
import { attributes } from "./posed.ts";

/** How many bytes a vertex takes: all that `attributes` names, one after another. */
const vertexBytes = 68;
const indexBytes = 4;

/** Where each part of a vertex lies in it, and how many numbers it has. */
const parts = {
  position: [0, 3],
  normal: [12, 3],
  tangent: [24, 4],
  coordinates: [40, 2],
  moreCoordinates: [48, 2],
} as const;
const [bonesAt, weightsAt] = [56, 64];

/** How many bytes a buffer may have: every card with Direct3D 11 takes as many, and one that refuses more would show no models. */
const mostBytes = 128 * 1024 * 1024;
/** How many vertices a page has room for at first, and at most. */
const room = { first: 4096, most: Math.floor(mostBytes / vertexBytes) };
/** How many corners of triangles there is room for beside each vertex. Most models have three to five. */
const cornersEach = 4;

/** A list on the card that grows as more is put in it. */
class Grown {
  buffer: WebGLBuffer | null = null;
  /** How many bytes it has room for, how many are taken, and how many of these are written. */
  room = 0;
  taken = 0;
  private written = 0;
  private waiting: { at: number; bytes: Uint8Array<ArrayBuffer> }[] = [];

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly target: number,
  ) {}

  /** Whether something in it is not on the card yet. */
  get waits(): boolean {
    return this.waiting.length > 0;
  }

  /** Takes bytes in, and gives where they begin. */
  put(bytes: Uint8Array<ArrayBuffer>): number {
    const at = this.taken;
    this.waiting.push({ at, bytes });
    this.taken += bytes.length;
    return at;
  }

  /** Writes what waits. True when it has another buffer since, with room for `least` bytes or more; no vertex array is to be bound. */
  send(least: number): boolean {
    const { gl, target, written, waiting } = this;
    if (waiting.length === 0) return false;
    const grows = this.taken > this.room;
    if (grows) this.grow(least);
    const all = new Uint8Array(this.taken - written);
    for (const { at, bytes } of waiting) all.set(bytes, at - written);
    gl.bindBuffer(target, this.buffer);
    gl.bufferSubData(target, written, all);
    gl.bindBuffer(target, null);
    this.written = this.taken;
    this.waiting = [];
    return grows;
  }

  // Goes on in a larger buffer, which the card copies what is written into.
  private grow(least: number): void {
    const { gl, target, buffer: before } = this;
    this.room = Math.max(least, this.taken, Math.min(this.room * 2, mostBytes));
    this.buffer = gl.createBuffer();
    // A buffer stays of the kind it is first bound as, and what has corners of triangles may not be copied into another kind.
    gl.bindBuffer(target, this.buffer);
    gl.bufferData(target, this.room, gl.STATIC_DRAW);
    gl.bindBuffer(target, null);
    if (before && this.written > 0) {
      gl.bindBuffer(gl.COPY_READ_BUFFER, before);
      gl.bindBuffer(gl.COPY_WRITE_BUFFER, this.buffer);
      gl.copyBufferSubData(gl.COPY_READ_BUFFER, gl.COPY_WRITE_BUFFER, 0, 0, this.written);
      gl.bindBuffer(gl.COPY_READ_BUFFER, null);
      gl.bindBuffer(gl.COPY_WRITE_BUFFER, null);
    }
    gl.deleteBuffer(before);
  }

  dispose(): void {
    this.gl.deleteBuffer(this.buffer);
  }
}

/** Geosets that are drawn from one vertex array. */
export class VertexPage {
  readonly vao: WebGLVertexArrayObject;
  private readonly vertices: Grown;
  private readonly corners: Grown;

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.vao = gl.createVertexArray();
    this.vertices = new Grown(gl, gl.ARRAY_BUFFER);
    this.corners = new Grown(gl, gl.ELEMENT_ARRAY_BUFFER);
  }

  /** The corners of its geosets' triangles. */
  get triangles(): WebGLBuffer | null {
    return this.corners.buffer;
  }

  /** Whether so many vertices more go in. */
  hasRoom(count: number): boolean {
    const { taken } = this.vertices;
    return taken === 0 || taken / vertexBytes + count <= room.most;
  }

  put(geoset: MapGeoset): GeosetPlace {
    const first = this.vertices.put(verticesOf(geoset)) / vertexBytes;
    const start = this.corners.put(cornersOf(geoset, first));
    return { page: this, first, start };
  }

  /** Writes to the card what is new. */
  send(): void {
    const { gl, vertices, corners } = this;
    if (!corners.waits) return;
    gl.bindVertexArray(null);
    const grown = vertices.send(room.first * vertexBytes);
    if (corners.send(room.first * cornersEach * indexBytes) || grown) this.point();
    gl.bindVertexArray(null);
  }

  // Has the vertex array read the buffers there are now.
  private point(): void {
    const { gl } = this;
    gl.bindVertexArray(this.vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.vertices.buffer);
    for (const name of Object.keys(parts) as (keyof typeof parts)[]) {
      const [at, size] = parts[name];
      gl.enableVertexAttribArray(attributes[name]);
      gl.vertexAttribPointer(attributes[name], size, gl.FLOAT, false, vertexBytes, at);
    }
    gl.enableVertexAttribArray(attributes.bones);
    gl.vertexAttribIPointer(attributes.bones, 4, gl.UNSIGNED_SHORT, vertexBytes, bonesAt);
    gl.enableVertexAttribArray(attributes.weights);
    gl.vertexAttribPointer(attributes.weights, 4, gl.UNSIGNED_BYTE, true, vertexBytes, weightsAt);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, this.triangles);
  }

  dispose(): void {
    this.gl.deleteVertexArray(this.vao);
    this.vertices.dispose();
    this.corners.dispose();
  }
}

/** Where a geoset is on the card: its first vertex, by which its triangles name theirs, and the byte its triangles start at. */
export type GeosetPlace = { page: VertexPage; first: number; start: number };

/** A geoset's vertices as the card has them. */
function verticesOf(geoset: MapGeoset): Uint8Array<ArrayBuffer> {
  const { positions, normals, tangents, coordinates, bones, weights } = geoset;
  const [one = new Float32Array(), other = one] = coordinates;
  const count = positions.length / 3;
  const bytes = new ArrayBuffer(count * vertexBytes);
  const [floats, shorts, all] = [
    new Float32Array(bytes),
    new Uint16Array(bytes),
    new Uint8Array(bytes),
  ];
  const lists: [from: ArrayLike<number>, size: number, at: number][] = [
    [positions, ...placeOf("position")],
    [normals, ...placeOf("normal")],
    ...(tangents ? [[tangents, ...placeOf("tangent")] as [Float32Array, number, number]] : []),
    [one, ...placeOf("coordinates")],
    [other, ...placeOf("moreCoordinates")],
  ];
  const across = vertexBytes / 4;
  for (const [from, size, at] of lists) {
    for (let v = 0, n = 0; v < count; v++)
      for (let i = 0; i < size; i++) floats[v * across + at + i] = from[n++] ?? 0;
  }
  for (let v = 0; v < count; v++) {
    // As a card has what it is given none of.
    if (!tangents) floats[v * across + placeOf("tangent")[1] + 3] = 1;
    for (let i = 0; i < 4; i++) {
      shorts[(v * vertexBytes + bonesAt) / 2 + i] = bones[v * 4 + i] ?? 0;
      all[v * vertexBytes + weightsAt + i] = weights[v * 4 + i] ?? 0;
    }
  }
  return all;
}

// How many numbers a part of a vertex has, and the first of the vertex's numbers that is its own.
function placeOf(name: keyof typeof parts): [size: number, at: number] {
  const [at, size] = parts[name];
  return [size, at / 4];
}

// A geoset's triangles by the page's vertices. One with a corner that the geoset does not have shows nothing.
function cornersOf({ indices, positions }: MapGeoset, first: number): Uint8Array<ArrayBuffer> {
  const corners = new Uint32Array(indices.length);
  const count = positions.length / 3;
  for (let at = 0; at < indices.length; at++) {
    const triangle = at - (at % 3);
    const whole =
      (indices[triangle] ?? count) < count &&
      (indices[triangle + 1] ?? count) < count &&
      (indices[triangle + 2] ?? count) < count;
    corners[at] = first + (whole ? (indices[at] ?? 0) : 0);
  }
  return new Uint8Array(corners.buffer);
}

/** The vertices of every model there is. */
export class VertexStore {
  private readonly pages: VertexPage[] = [];

  constructor(private readonly gl: WebGL2RenderingContext) {}

  /** Takes a geoset in, which `send` puts on the card. */
  put(geoset: MapGeoset): GeosetPlace {
    let page = this.pages.at(-1);
    if (!page?.hasRoom(geoset.positions.length / 3)) {
      page = new VertexPage(this.gl);
      this.pages.push(page);
    }
    return page.put(geoset);
  }

  /** Writes to the card what is new; for before a picture is drawn. */
  send(): void {
    for (const page of this.pages) page.send();
  }

  dispose(): void {
    for (const page of this.pages) page.dispose();
  }
}
