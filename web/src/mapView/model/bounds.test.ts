import { describe, expect, it } from "vitest";
import { framingOf } from "./bounds.ts";
import { blends, teamGlowId } from "./layers.ts";
import type { MapGeoset, MapModel } from "./model.ts";

/** A geoset from one corner to the other, moved by the bone `bone`, with a layer of this sort. */
function geoset(
  [from, to]: [number[], number[]],
  { blend = blends.none, texture = "a.blp" as string | number, bone = 0 } = {},
): MapGeoset {
  const layer = { blend, texture: { name: texture, across: false, down: false } };
  return {
    positions: new Float32Array([...from, ...to]),
    bones: new Uint16Array([bone, 0, 0, 0, bone, 0, 0, 0]),
    weights: new Uint8Array([255, 0, 0, 0, 255, 0, 0, 0]),
    layers: [layer],
  } as unknown as MapGeoset;
}

/** A model of these geosets whose bones are moved so far along x. */
function model(geosets: MapGeoset[], moved: number[] = []): MapModel {
  const poses = moved.flatMap((x) => [1, 0, 0, x, 0, 1, 0, 0, 0, 0, 1, 0]);
  const animation = { bones: moved.length, boneTexels: 3, poses: new Float32Array(poses) };
  return { geosets, animation } as unknown as MapModel;
}

const body: [number[], number[]] = [
  [-10, -10, 0],
  [10, 10, 100],
];
const wide: [number[], number[]] = [
  [-500, -500, 0],
  [500, 500, 0],
];

describe("what a camera has in view of a model", () => {
  it("is its body, without the glow and the effects around it", () => {
    const whole = model([
      geoset(body),
      geoset(wide, { blend: blends.add }),
      geoset(wide, { blend: blends.blend, texture: teamGlowId }),
    ]);
    const { middle, radius } = framingOf(whole, []);
    expect(middle).toEqual([0, 0, 50]);
    expect(radius).toBeCloseTo(Math.hypot(20, 20, 100) / 2);
  });

  it("is where the animation has it as it starts", () => {
    const posed = model([geoset(body), geoset(body, { bone: 1 })], [0, 40]);
    expect(framingOf(posed, []).middle).toEqual([20, 0, 50]);
  });

  it("is the first of the boxes its file gives that has a size, for a model of effects alone", () => {
    const empty = { MinimumExtent: [0, 0, 0], MaximumExtent: [0, 0, 0] };
    const given = { MinimumExtent: [0, 0, 0], MaximumExtent: [0, 0, 60] };
    expect(framingOf(model([]), [undefined, empty, given])).toEqual({
      middle: [0, 0, 30],
      radius: 30,
    });
    expect(framingOf(model([]), [empty])).toEqual({ middle: [0, 0, 0], radius: 100 });
  });
});
