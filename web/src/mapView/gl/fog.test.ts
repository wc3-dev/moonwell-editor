import { describe, expect, test } from "vitest";
import type { MapFog } from "../../bridge/index.ts";
import { fogAt, onBlended } from "./fog.ts";

const eye = [1, 2, 3];
const fog: MapFog = {
  style: 1,
  start: 500,
  end: 4000,
  density: 0.5,
  color: 0x804020,
  heightStart: 700,
  heightEnd: 200,
  linearStart: 1000,
  linearEnd: 6000,
  most: 0.6,
};

describe("the fog a mode draws", () => {
  test("HD and Definitive Edition have the map's as it is", () => {
    expect(fogAt(fog, true, eye)).toEqual({ ...fog, eye });
  });

  test("Classic has no limit to it", () => {
    expect(fogAt(fog, false, eye)).toEqual({ ...fog, most: 1, eye });
  });

  test("Classic has the linear fog that comes with the one by height", () => {
    const linear = { ...fog, style: 0, start: 1000, end: 6000, most: 1, eye };
    expect(fogAt({ ...fog, style: 3 }, false, eye)).toEqual(linear);
  });

  test("what blends goes by the limit only in the fog by height", () => {
    const high = fogAt({ ...fog, style: 3 }, true, eye);
    expect(onBlended(high)).toBe(high);
    expect(onBlended(fogAt(fog, true, eye))?.most).toBe(1);
    expect(onBlended(null)).toBeNull();
  });
});
