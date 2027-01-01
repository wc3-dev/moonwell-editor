import { mat3, mat4 } from "gl-matrix";
import { describe, expect, it, vi } from "vitest";
import { blends } from "../model/layers.ts";
import { CastPass } from "./castPass.ts";
import type { Drawn } from "./modelPass.ts";
import { blockRecords, type PosedFrame, recordInts, type Standing } from "./posed.ts";
import { listening } from "./testing.ts";

vi.mock("./program.ts", () => ({ fullScreen: "", shaders: () => [], program: () => ({}) }));

const frame = (time: number) =>
  ({
    ...{ viewProjection: mat4.create(), camera: mat3.create(), time, relief: {} },
    ...{ terrain: { columns: 5, rows: 5, left: 0, bottom: 0 }, frames: {}, sheet: {} },
  }) as unknown as PosedFrame;

const [page, list] = [{ vao: "vertices" }, { texture: "list" }];

/** So many copies of a model whose loop takes two seconds, that begin at `first` in the sheet. */
const standing = (count: number, first = 0) =>
  ({
    stored: {
      model: { animation: { boneTexels: 3, frames: 60, rate: 30, stride: 2 } },
      poses: { first: 500, texels: 9, rows: 60 },
      looks: { first: 70, texels: 4, rows: 1 },
    },
    ...{ first, room: { count, first: 12, page: list }, cliff: false, strength: 1 },
  }) as unknown as Standing;

/** A geoset whose triangles begin at `start`, with one layer. */
const drawn = (start: number, layer: object = {}) =>
  ({
    geoset: { indices: [0, 1, 2], look: 6 },
    place: { page, first: 0, start },
    layers: [{ layer: { blend: 0, look: 7, coordinates: 1, ...layer }, texture: "leaves" }],
  }) as unknown as Drawn;

/** What a pass draws: how many copies of which triangles each call has, and the records it was given. */
function cast(many: boolean, add: (pass: CastPass) => void, time = 0) {
  const { gl, told } = listening();
  const calls: { copies: number; start: number }[][] = [];
  const multi = (...given: unknown[]) => {
    const [starts, copies] = [given[4], given[6]] as Int32Array[];
    calls.push(
      Array.from({ length: given[8] as number }, (_, draw) => ({
        copies: copies?.[draw] ?? 0,
        start: starts?.[draw] ?? 0,
      })),
    );
  };
  const context = new Proxy(gl, {
    get: (target, name: string) =>
      name === "getExtension"
        ? () => (many ? { multiDrawElementsInstancedWEBGL: multi } : null)
        : Reflect.get(target, name),
  });
  const pass = new CastPass(context, "sun");
  pass.begin(frame(time));
  add(pass);
  pass.draw();
  const [, , records] = told.find(([name]) => name === "bufferData") ?? [];
  return { told, calls, records: records as Int32Array | undefined };
}

describe("CastPass", () => {
  it("draws all that share their vertices in one call, and cut out what has holes by its picture", () => {
    const { calls, told } = cast(true, (pass) => {
      pass.add(standing(3), drawn(0));
      pass.add(standing(5), drawn(24, { blend: blends.key }));
      pass.add(standing(4), drawn(12));
      pass.add(standing(6), drawn(36, { twoSided: true }));
    });
    expect(calls).toEqual([
      [
        { copies: 3, start: 0 },
        { copies: 4, start: 12 },
      ],
      [{ copies: 6, start: 36 }],
      [{ copies: 5, start: 24 }],
    ]);
    const bound = told.filter(
      ([name, , texture]) => name === "bindTexture" && texture === "leaves",
    );
    expect(bound).toHaveLength(1);
  });

  it("draws the same one by one where the browser cannot draw many at once", () => {
    const { told } = cast(false, (pass) => {
      pass.add(standing(3), drawn(0));
      pass.add(standing(4), drawn(12));
    });
    const numbers = told.filter(([, uniform]) => uniform === "drawn").map(([, , draw]) => draw);
    const draws = told.filter(([name]) => name === "drawElementsInstanced");
    expect(numbers).toEqual([0, 1]);
    expect(draws.map(([, , , , start, copies]) => [start, copies])).toEqual([
      [0, 3],
      [12, 4],
    ]);
  });

  it("leaves out what leaves no depth", () => {
    const { calls } = cast(true, (pass) => pass.add(standing(3), drawn(0, { noDepth: true })));
    expect(calls).toEqual([]);
  });

  it("goes on in another block where one is full, each at a place that every card takes", () => {
    const { calls, told, records } = cast(true, (pass) => {
      for (let draw = 0; draw < blockRecords + 10; draw++) pass.add(standing(1, draw), drawn(0));
      pass.add(standing(1, 999), drawn(0, { twoSided: true }));
    });
    expect(calls.map(({ length }) => length)).toEqual([blockRecords, 10, 1]);
    const blocks = told.filter(([name]) => name === "bindBufferRange");
    const starts = blocks.map(([, , , , start]) => start as number);
    expect(starts.map((start) => start % 256)).toEqual([0, 0, 0]);
    // Each call's first record is that of its first draw, and a whole block is there from each on.
    const firsts = starts.map((start) => records?.[start / 4 + 1]);
    expect(firsts).toEqual([0, blockRecords, 999]);
    const last = starts.at(-1) ?? 0;
    expect((records?.length ?? 0) * 4).toBeGreaterThanOrEqual(last + blockRecords * recordInts * 4);
  });

  it("tells each draw where its copies, frames and looks are, by a clock that stays exact", () => {
    const days = 14 * 24 * 60 * 60;
    const { records } = cast(true, (pass) => pass.add(standing(3, 40), drawn(0)), days + 0.3);
    const ints = [...(records?.subarray(0, recordInts) ?? [])];
    // The bones' three texels, and two rows a frame.
    expect(ints.slice(0, 4)).toEqual([12, 40, 60, 3 | (2 << 3)]);
    expect(ints.slice(4, 12)).toEqual([500, 9, 59, 6, 70, 4, 0, 7]);
    const [rate, strength, time] = new Float32Array(Int32Array.from(ints).buffer, 48, 3);
    expect([rate, strength, time]).toEqual([30, 1, expect.closeTo(0.3, 4)]);
  });
});
