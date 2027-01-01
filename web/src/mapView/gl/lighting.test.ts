import { describe, expect, it } from "vitest";
import type { SceneLight } from "../../bridge/index.ts";
import { lighting, litGlsl } from "./lighting.ts";
import { glslFunction } from "./testing.ts";

const sun: SceneLight = {
  toward: [0, 0, 2],
  color: [1.3, 1.3, 1.3],
  ambient: [0.2, 0.1, 0.1],
  sky: 0.12,
};

describe("lighting", () => {
  it("takes the light's own colours, its direction made a unit vector", () => {
    const classic = lighting(sun, false, "terrain");
    expect(classic.pbr).toBe(false);
    expect(classic.toward).toEqual([0, 0, 1]);
    expect(classic.color).toEqual([1.3, 1.3, 1.3]);
    expect(classic.ambient).toEqual([0.2, 0.1, 0.1]);
    expect(classic.sky).toBeNull();
  });

  it("counts the sky's light less on the terrain than on models, as the game's shaders do", () => {
    const terrain = lighting(sun, true, "terrain");
    const units = lighting(sun, true, "units");
    expect(terrain.pbr).toBe(true);
    expect(terrain.skyStrength).toBe(0.12);
    expect(terrain.skyGain).toBe(0.4);
    expect(units.skyGain).toBe(1);
  });
});

describe("the shadows' soft edge", () => {
  const [weight, first, second] = ["firstWeight", "firstRead", "secondRead"].map((name) =>
    glslFunction(litGlsl, name, name === "firstWeight" ? [] : ["firstWeight"]),
  ) as [(at: number) => number, (at: number) => number, (at: number) => number];
  const texels = [0, 1, 1, 0, 1, 0, 0, 1, 1, 1];
  /** What the card reads at a place along a row of texels: what the two beside it have, blended by how near they are. */
  const read = (place: number) => {
    const left = Math.floor(place - 0.5);
    const share = place - 0.5 - left;
    return (texels[left] ?? 0) * (1 - share) + (texels[left + 1] ?? 0) * share;
  };

  it.each([2, 3.25, 4.5, 5.999, 6.01])("is as soft by two reads as by three, at %f", (at) => {
    const three = read(at + 0.5 - 1) + read(at + 0.5) + read(at + 0.5 + 1);
    const two = weight(at) * read(first(at)) + (3 - weight(at)) * read(second(at));
    expect(two).toBeCloseTo(three, 6);
  });
});
