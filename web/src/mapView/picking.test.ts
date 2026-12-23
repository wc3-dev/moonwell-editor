import { describe, expect, it } from "vitest";
import type { CameraMark, RegionMark } from "../bridge/index.ts";
import { cameraAt, colorToNumber, numberToColor, regionAt } from "./picking.ts";

const region = (
  name: string,
  left: number,
  bottom: number,
  right: number,
  top: number,
): RegionMark => ({
  name,
  ref: `gg_rct_${name}`,
  left,
  bottom,
  right,
  top,
  color: 0xff0000,
  creation: 0,
  weather: "",
  sound: "",
});

const camera = (name: string, x: number, y: number): CameraMark => ({
  name,
  ref: `gg_cam_${name}`,
  x,
  y,
  z: 0,
  rotation: 90,
  angleOfAttack: 304,
  distance: 1650,
  fieldOfView: 70,
  roll: 0,
  farZ: 5000,
  nearZ: 16,
  localPitch: 0,
  localYaw: 0,
  localRoll: 0,
});

describe("numbers as colours", () => {
  it("round-trip, and 0 is nothing", () => {
    for (const n of [1, 255, 256, 70000, 2 ** 24 - 1]) {
      const [r, g, b, a] = numberToColor(n);
      expect(colorToNumber(r, g, b, a)).toBe(n);
    }
    expect(colorToNumber(0, 0, 0, 0)).toBe(0);
    expect(colorToNumber(5, 0, 0, 0)).toBe(0); // not drawn by the pick pass
  });
});

describe("regionAt", () => {
  it("gives the smallest region that holds the point", () => {
    const outer = region("Outer", 0, 0, 1000, 1000);
    const inner = region("Inner", 100, 100, 300, 300);
    expect(regionAt([outer, inner], 200, 200)?.name).toBe("Inner");
    expect(regionAt([outer, inner], 900, 900)?.name).toBe("Outer");
    expect(regionAt([outer, inner], 2000, 0)).toBeNull();
  });
});

describe("cameraAt", () => {
  it("gives the nearest camera within the radius only", () => {
    const cameras = [camera("Near", 50, 0), camera("Far", 400, 0)];
    expect(cameraAt(cameras, 0, 0, 100)?.name).toBe("Near");
    expect(cameraAt(cameras, 0, 0, 20)).toBeNull();
  });
});
