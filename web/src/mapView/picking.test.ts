import { describe, expect, it } from "vitest";
import { cameraAt, colorToNumber, numberToColor, regionAt } from "./picking.ts";
import { cameraMark, regionMark } from "./testing.ts";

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
    const outer = regionMark({ name: "Outer", right: 1000, top: 1000 });
    const inner = regionMark({ name: "Inner", left: 100, bottom: 100, right: 300, top: 300 });
    expect(regionAt([outer, inner], 200, 200)?.name).toBe("Inner");
    expect(regionAt([outer, inner], 900, 900)?.name).toBe("Outer");
    expect(regionAt([outer, inner], 2000, 0)).toBeNull();
  });
});

describe("cameraAt", () => {
  it("gives the nearest camera within the radius only", () => {
    const cameras = [cameraMark({ name: "Near", x: 50 }), cameraMark({ name: "Far", x: 400 })];
    expect(cameraAt(cameras, 0, 0, 100)?.name).toBe("Near");
    expect(cameraAt(cameras, 0, 0, 20)).toBeNull();
  });
});
