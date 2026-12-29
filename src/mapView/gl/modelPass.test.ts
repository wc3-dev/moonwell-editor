import { mat3, mat4 } from "gl-matrix";
import { expect, it, vi } from "vitest";
import type { MapLayer } from "../model/model.ts";
import { CastPass } from "./castPass.ts";
import { type Drawn, type ModelFrame, ModelPass } from "./modelPass.ts";
import type { Standing } from "./posed.ts";
import { listening, plainLight } from "./testing.ts";

vi.mock("./program.ts", () => ({ fullScreen: "", shaders: () => [], program: () => ({}) }));

const frame = (change: Partial<ModelFrame> = {}): ModelFrame => ({
  viewProjection: mat4.create(),
  camera: mat3.create(),
  time: 0,
  terrain: { columns: 5, rows: 5, left: 0, bottom: 0 },
  relief: {},
  light: plainLight,
  picking: false,
  faces: () => {},
  ...change,
});
/** A copy of a model whose loop takes two seconds. */
const standing = {
  stored: { model: { animation: { boneTexels: 3, frames: 60, rate: 30, stride: 0 } } },
  copies: {},
  room: { kept: new Uint32Array(1), count: 1, first: 0, page: { texture: {} } },
  cliff: false,
  strength: 1,
} as unknown as Standing;
/** A geoset of one see-through layer that leaves no depth. */
const drawn = {
  geoset: { indices: [0, 1, 2], solid: false, look: 0 },
  joined: null,
} as unknown as Drawn;
const glow = {
  layer: { blend: 2, noDepth: true, look: 1, texture: {} } as unknown as MapLayer,
  ...{ texture: {}, pages: null, orm: null, normalMap: null, emissive: null, bits: 0 },
};

it.each([true, false])("leaves the depth of whatever is picked by it: %s", (picking) => {
  const { gl, told } = listening();
  const pass = new ModelPass(gl);
  pass.begin(frame({ picking }));
  pass.use(standing);
  pass.draw(drawn, [glow], true);
  expect(told.filter(([name]) => name === "depthMask")).toEqual([["depthMask", picking]]);
});

it("goes by a clock that stays exact however long the page is open", () => {
  const { gl, told } = listening();
  const days = 14 * 24 * 60 * 60;
  const [geosets, shadows] = [new ModelPass(gl), new CastPass(gl)];
  geosets.begin(frame({ time: days + 0.3 }));
  geosets.use(standing);
  shadows.begin("whole", frame({ time: days + 0.3 }));
  shadows.use(standing);
  const paces = told.filter(([, uniform]) => uniform === "pace");
  expect(paces.map(([, , rate, , time]) => [rate, time])).toEqual([
    [30, expect.closeTo(0.3, 4)],
    [30, expect.closeTo(0.3, 4)],
  ]);
});
