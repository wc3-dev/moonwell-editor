import { describe, expect, it } from "vitest";
import type { MapGeoset } from "../model/model.ts";
import { type GeosetPlace, VertexStore } from "./vertices.ts";

/** A context whose buffers can be looked into, and how many writes they had. */
function buffers() {
  type Made = { bytes: Uint8Array };
  const bound = new Map<string, Made | null>();
  const counts = { made: 0, writes: 0 };
  const of = (target: string) => bound.get(target)?.bytes ?? new Uint8Array();
  const gl = {
    ...{ ARRAY_BUFFER: "vertices", ELEMENT_ARRAY_BUFFER: "corners" },
    ...{ COPY_READ_BUFFER: "from", COPY_WRITE_BUFFER: "to" },
    createBuffer: (): Made => {
      counts.made++;
      return { bytes: new Uint8Array() };
    },
    deleteBuffer: () => {},
    bindBuffer: (target: string, buffer: Made | null) => bound.set(target, buffer),
    bufferData: (target: string, size: number) => {
      const buffer = bound.get(target);
      if (buffer) buffer.bytes = new Uint8Array(size);
    },
    bufferSubData: (target: string, at: number, bytes: Uint8Array) => {
      counts.writes++;
      of(target).set(bytes, at);
    },
    copyBufferSubData: (from: string, to: string, at: number, into: number, size: number) =>
      of(to).set(of(from).subarray(at, at + size), into),
    createVertexArray: () => ({}),
    bindVertexArray: () => {},
    enableVertexAttribArray: () => {},
    // The vertices are those that are bound as their parts are told of.
    vertexAttribPointer: () => {
      vertices.now = of("vertices");
    },
    vertexAttribIPointer: () => {},
  };
  const vertices: { now: Uint8Array } = { now: new Uint8Array() };
  return { gl: gl as unknown as WebGL2RenderingContext, vertices, counts };
}

/** A geoset of a triangle with these three numbers as its places along x. */
const triangle = (places: number[], more: Partial<MapGeoset> = {}) =>
  ({
    positions: Float32Array.from(places.flatMap((x) => [x, 1, 2])),
    normals: Float32Array.from(places.flatMap(() => [0, 0, 1])),
    tangents: null,
    coordinates: [Float32Array.from(places.flatMap((x) => [x / 10, 0.5]))],
    bones: Uint16Array.from(places.flatMap((_, v) => [v, 300, 0, 0])),
    weights: Uint8Array.from(places.flatMap(() => [200, 55, 0, 0])),
    indices: Uint16Array.from([0, 1, 2]),
    ...more,
  }) as unknown as MapGeoset;

/** What a vertex on the card has. */
function vertexAt(bytes: Uint8Array, vertex: number) {
  const view = new DataView(bytes.buffer, bytes.byteOffset + vertex * 68, 68);
  const floats = (at: number, count: number) =>
    Array.from({ length: count }, (_, i) => view.getFloat32(at + i * 4, true));
  return {
    position: floats(0, 3),
    tangent: floats(24, 4),
    coordinates: floats(40, 4).map((part) => Math.round(part * 100) / 100),
    bones: [0, 1].map((bone) => view.getUint16(56 + bone * 2, true)),
    weights: [0, 1].map((weight) => view.getUint8(64 + weight)),
  };
}

/** The vertices that the corners of a geoset's triangles name. */
function cornersOf({ page, start }: GeosetPlace, count = 3): number[] {
  const { bytes } = page.triangles as unknown as { bytes: Uint8Array };
  return [...new Uint32Array(bytes.buffer, bytes.byteOffset + start, count)];
}

describe("VertexStore", () => {
  it("has the vertices of every geoset one after another, which their triangles name by where they are", () => {
    const { gl, vertices } = buffers();
    const store = new VertexStore(gl);
    const [one, two] = [store.put(triangle([10, 20, 30])), store.put(triangle([40, 50, 60]))];
    store.send();
    expect([one.first, two.first, two.page === one.page]).toEqual([0, 3, true]);
    expect([cornersOf(one), cornersOf(two)]).toEqual([
      [0, 1, 2],
      [3, 4, 5],
    ]);
    expect(vertexAt(vertices.now, 4)).toEqual({
      position: [50, 1, 2],
      // As a card has what it is not given.
      tangent: [0, 0, 0, 1],
      // The second are the first where there are none.
      coordinates: [5, 0.5, 5, 0.5],
      bones: [1, 300],
      weights: [200, 55],
    });
  });

  it("has a geoset's own tangents and second coordinates", () => {
    const { gl, vertices } = buffers();
    const store = new VertexStore(gl);
    const more = {
      tangents: Float32Array.from({ length: 12 }, (_, i) => i),
      coordinates: [new Float32Array(6), Float32Array.from([0, 0, 0.25, 0.75, 0, 0])],
    };
    store.put(triangle([1, 2, 3], more));
    store.send();
    const { tangent, coordinates } = vertexAt(vertices.now, 1);
    expect([tangent, coordinates]).toEqual([
      [4, 5, 6, 7],
      [0, 0, 0.25, 0.75],
    ]);
  });

  it("writes what is new at once, and nothing twice", () => {
    const { gl, counts } = buffers();
    const store = new VertexStore(gl);
    for (const x of [1, 2, 3]) store.put(triangle([x, x, x]));
    store.send();
    expect(counts.writes).toBe(2);
    store.send();
    expect(counts.writes).toBe(2);
  });

  it("keeps what it has as it grows", () => {
    const { gl, vertices, counts } = buffers();
    const store = new VertexStore(gl);
    const many = (x: number) => triangle(Array.from({ length: 3000 }, () => x));
    const places = [store.put(many(7))];
    store.send();
    const { made } = counts;
    places.push(store.put(many(8)));
    store.send();
    expect(counts.made).toBeGreaterThan(made);
    expect(places.map(({ first }) => vertexAt(vertices.now, first + 2999).position[0])).toEqual([
      7, 8,
    ]);
    expect(places.map((place) => cornersOf(place)[2])).toEqual([2, 3002]);
  });

  it("never asks for a buffer that a card may refuse, and goes on in another where one is full", () => {
    const sizes: number[] = [];
    const { gl: plain } = buffers();
    const gl = { ...plain, bufferData: (_: string, size: number) => void sizes.push(size) };
    const quiet = { bufferSubData: () => {}, copyBufferSubData: () => {} };
    const store = new VertexStore({ ...gl, ...quiet } as unknown as WebGL2RenderingContext);
    const large = triangle(Array.from({ length: 65536 }, () => 1));
    // 128 MB hold 30 of these.
    const places = Array.from({ length: 31 }, () => {
      const place = store.put(large);
      store.send();
      return place;
    });
    expect(Math.max(...sizes)).toBe(128 * 1024 * 1024);
    const pages = places.map(({ page }) => page);
    expect([pages[29] === pages[0], pages[30] === pages[0]]).toEqual([true, false]);
  });

  it("shows nothing of a triangle with a corner that there is not, and never another model's", () => {
    const { gl } = buffers();
    const store = new VertexStore(gl);
    store.put(triangle([1, 2, 3]));
    const broken = store.put(
      triangle([1, 2, 3], { indices: Uint16Array.from([0, 1, 9, 2, 1, 0]) }),
    );
    store.put(triangle([1, 2, 3]));
    store.send();
    expect(cornersOf(broken, 6)).toEqual([3, 3, 3, 5, 4, 3]);
  });
});
