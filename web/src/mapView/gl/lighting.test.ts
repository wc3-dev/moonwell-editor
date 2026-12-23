import { describe, expect, it } from "vitest";
import type { SceneLight } from "../../bridge/index.ts";
import { lighting } from "./lighting.ts";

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
