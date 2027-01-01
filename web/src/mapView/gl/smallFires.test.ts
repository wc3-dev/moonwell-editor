import { mat4 } from "gl-matrix";
import { expect, it, vi } from "vitest";
import { footman } from "../testing.ts";
import { thingBatches } from "./batches.ts";
import type { Land } from "./land.ts";
import type { Lighting } from "./lighting.ts";
import type { ModelKit } from "./modelKit.ts";
import { ModelLayer } from "./models.ts";
import { anyGl } from "./testing.ts";

vi.mock("./program.ts", async () => (await import("./testing.ts")).floatTextures);

it("draws a small copy of a fire as long as its particles are in the picture", async () => {
  // Its particles stay where they are born, and reach 60 to every side of there, however small the copy is.
  const animation = { frames: 1, poses: new Float32Array(), boneTexels: 0 };
  const model = {
    geosets: [],
    links: [],
    effects: false,
    animation,
    emitters: [{ reach: 60, texture: { name: "a.blp" } }],
  };
  const drawn: number[] = [];
  const kit = {
    store: {
      send: () => null,
      model: async () => ({ model, geosets: [], emitters: [{}] }),
      texture: async () => ({}),
      isClear: () => false,
    },
    particles: {
      begin: () => {},
      use: () => {},
      draw: (_: unknown, count: number) => void drawn.push(count),
    },
  };
  const land = { terrain: { left: 0, bottom: 0 }, textures: {}, reach: 0 } as unknown as Land;
  const layer = new ModelLayer(
    anyGl().gl,
    land,
    kit as unknown as ModelKit,
    () => {},
    () => {},
  );
  // The picture's edge lies at 100, and the fire 30 past it.
  const picture = mat4.ortho(mat4.create(), -100, 100, -100, 100, -100, 100);
  for (const scale of [1, 0.25]) {
    const fire = footman({
      model: "Fire.mdl",
      x: 130,
      scaleX: scale,
      scaleY: scale,
      scaleZ: scale,
    });
    layer.replace(thingBatches([fire], layer.batches));
    await layer.load([0, 0]);
    layer.draw(picture, { eye: [0, 0, 0] } as unknown as Lighting, ["blended"]);
  }
  expect(drawn).toEqual([1, 1]);
});
