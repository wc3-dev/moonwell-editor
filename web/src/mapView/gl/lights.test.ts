import { describe, expect, it, vi } from "vitest";
import type { SceneLight, SceneLights } from "../../bridge/index.ts";
import { Lights } from "./lights.ts";
import type { SkyMaps } from "./sky.ts";
import { anyGl } from "./testing.ts";

vi.mock("./program.ts", () => ({
  fullScreen: "",
  shaders: () => [],
  program: () => ({}),
}));

const light = (red: number): SceneLight => ({
  toward: [0, 0, 2],
  color: [red, 0, 0],
  ambient: [0, 0, 0],
  sky: 0.5,
});
const lightsOf = (red: number, night: number): SceneLights => ({
  terrain: light(red),
  units: light(red / 2),
  sky: "day",
  waterSky: "day water",
  nightSky: "night",
  nightWaterSky: "night water",
  night,
});
const [noon, night] = [lightsOf(1, 0), lightsOf(0.2, 1)];
const mapsOf = (path: string) =>
  ({ light: path, mirror: path, side: 4, levels: 3 }) as unknown as SkyMaps;

function made(pbr: boolean, load = vi.fn(async (path: string) => mapsOf(path) as SkyMaps | null)) {
  const shadow = () => ({ texture: {}, matrix: [], on: false }) as never;
  const lights = new Lights(anyGl().gl, pbr ? {} : null, noon, load, shadow);
  return { lights, load };
}

describe("the lights a map is drawn by", () => {
  it("are those of the hour that shows, and noon's for its pictures", async () => {
    const { lights, load } = made(true);
    expect(lights.now).toBe(lights.noon);
    await lights.set(noon, night, () => {});
    const { now } = lights;
    expect([now.terrain.color[0], now.units.color[0], now.terrain.toward]).toEqual([
      0.2,
      0.1,
      [0, 0, 1],
    ]);
    expect([now.terrain, now.units, now.water].map(({ sky }) => sky?.light)).toEqual([
      "night",
      "night",
      "night water",
    ]);
    expect([lights.noon.terrain.color[0], lights.noon.water.sky?.light]).toEqual([1, "day water"]);
    expect(load).toHaveBeenCalledTimes(4);
  });

  it("have the sky before until another has loaded, and load each once", async () => {
    const { lights, load } = made(true);
    await lights.set(noon, noon, () => {});
    const redraw = vi.fn();
    const turning = lights.set(noon, night, redraw);
    expect([lights.now.terrain.color[0], lights.now.terrain.sky?.light]).toEqual([0.2, "day"]);
    await turning;
    expect(lights.now.terrain.sky?.light).toBe("night");
    expect(redraw).toHaveBeenCalledTimes(2);
    await lights.set(noon, noon, redraw);
    expect(lights.now.terrain.sky?.light).toBe("day");
    expect(load).toHaveBeenCalledTimes(4);
  });

  it("have a sky between the day's and the night's while the one goes over into the other", async () => {
    const { lights, load } = made(true);
    const dusk = lightsOf(0.5, 0.25);
    await lights.set(noon, dusk, () => {});
    const { terrain, units, water } = lights.now;
    expect(terrain.sky).toMatchObject({ side: 4, levels: 3 });
    expect(["day", "night"]).not.toContain(terrain.sky?.light);
    expect(units.sky).toBe(terrain.sky);
    expect(water.sky).not.toBe(terrain.sky);
    expect(lights.noon.terrain.sky?.light).toBe("day");
    // The next hour's is drawn over it.
    await lights.set(noon, lightsOf(0.4, 0.5), () => {});
    expect(lights.now.terrain.sky).toBe(terrain.sky);
    expect(load).toHaveBeenCalledTimes(4);
    // One that is the same by night needs no other.
    await lights.set(noon, { ...dusk, nightWaterSky: "day water" }, () => {});
    expect(lights.now.water.sky?.light).toBe("day water");
    await lights.set(noon, { ...dusk, nightSky: "" }, () => {});
    expect(lights.now.terrain.sky?.light).toBe("day");
  });

  it("are those wanted last, whichever sky comes first", async () => {
    let late = (_: SkyMaps | null) => {};
    const slow = new Promise<SkyMaps | null>((resolve) => {
      late = resolve;
    });
    const { lights } = made(
      true,
      vi.fn((path) => (path === "night" ? slow : Promise.resolve(mapsOf(path)))),
    );
    const turning = lights.set(noon, night, () => {});
    await lights.set(noon, noon, () => {});
    late(mapsOf("night"));
    await turning;
    expect([lights.now.terrain.color[0], lights.now.terrain.sky?.light]).toEqual([1, "day"]);
  });

  it("have a plain sky where there is none, and none in Classic", async () => {
    const missing = made(
      true,
      vi.fn(async () => null),
    );
    const plain = missing.lights.now.terrain.sky;
    await missing.lights.set(noon, night, () => {});
    expect(plain).not.toBeNull();
    expect(missing.lights.now.water.sky).toBe(plain);

    const classic = made(false);
    await classic.lights.set(noon, night, () => {});
    expect([classic.lights.now.terrain.sky, classic.load.mock.calls]).toEqual([null, []]);
    expect(classic.lights.now.water).toBe(classic.lights.now.units);
  });
});
