import { vec3, vec4 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { eye, framed } from "../camera.ts";
import { shadowed, sunView } from "./shadows.ts";

/** Where `sunView` puts a world point, as x, y and depth from 0 to 1. */
function onMap(matrix: ReturnType<typeof sunView>, point: [number, number, number]): number[] {
  const out = vec4.transformMat4(vec4.create(), [...point, 1], matrix);
  return [0, 1, 2].map((axis) => ((out[axis] ?? 0) / (out[3] ?? 1)) * 0.5 + 0.5);
}

describe("sunView", () => {
  const toward = vec3.normalize(vec3.create(), [-0.24, -0.41, 0.88]) as [number, number, number];

  it("puts the camera's target in the middle of the shadow map", () => {
    const [x, y] = onMap(sunView([100, 200, 50], toward, 1000), [100, 200, 50]);
    expect(x).toBeCloseTo(0.5, 5);
    expect(y).toBeCloseTo(0.5, 5);
  });

  it("puts a point nearer the sun on the same spot of the map, nearer", () => {
    const matrix = sunView([0, 0, 0], toward, 1000);
    const ground = onMap(matrix, [300, -200, 0]);
    const above = onMap(matrix, [300 + toward[0] * 400, -200 + toward[1] * 400, toward[2] * 400]);
    expect(above[0]).toBeCloseTo(ground[0] ?? 0, 5);
    expect(above[1]).toBeCloseTo(ground[1] ?? 0, 5);
    expect(above[2]).toBeLessThan(ground[2] ?? 0);
  });

  it("covers `reach` either side of the target", () => {
    const [x] = onMap(sunView([0, 0, 0], [0, 0, 1], 1000), [1000, 0, 0]);
    expect(Math.abs((x ?? 0) - 0.5)).toBeCloseTo(0.5, 5);
  });

  it("works for a sun straight overhead", () => {
    const [x, y] = onMap(sunView([0, 0, 0], [0, 0, 1], 500), [0, 0, 0]);
    expect(x).toBeCloseTo(0.5, 5);
    expect(y).toBeCloseTo(0.5, 5);
  });
});

describe("the ground that has shadows", () => {
  /** A square map around 0, 0, so many tiles wide. */
  const mapOf = (tiles: number) => {
    const half = tiles * 64;
    return { left: -half, bottom: -half, right: half, top: half };
  };
  const map = mapOf(256);
  const view = { x: 100, y: 200, z: 50, distance: 1650, yaw: 0, pitch: 1 };

  it("grows with the camera's distance, within bounds", () => {
    const from = (distance: number, pitch = 1) =>
      shadowed({ ...view, z: 0, distance, pitch }, 0, map).reach;
    expect(from(1000)).toBeGreaterThan(from(500));
    expect(from(10)).toBe(from(100));
    expect(from(1e6)).toBe(from(1e7));
    // From low over the ground they are not to be coarse.
    expect(from(9500, 0.06)).toBeLessThan(from(9500));
  });

  it("is around what the camera looks at, but where that is far ahead around a point nearer to it", () => {
    expect(shadowed(view, 50, map).middle).toEqual(
      [100, 200, 50].map((each) => expect.closeTo(each)),
    );
    const far = { ...view, distance: 9500, pitch: 0.06 };
    const { middle, reach } = shadowed(far, 50, map);
    expect(middle[0]).toBeCloseTo(100);
    // The camera is some 9480 to the south of what it looks at.
    expect(middle[1]).toBeLessThan(200 - 9480 + reach);
    expect(middle[1]).toBeGreaterThan(200 - 9480);
  });

  /** Whether the sun sees a point of flat ground for a view of a map. */
  const isSunlit = (
    [x, y]: readonly [number, number],
    seen: typeof view,
    on: typeof map,
    toward: [number, number, number] = [-0.24, -0.41, 0.88],
  ) => {
    const { middle, reach } = shadowed(seen, 0, on);
    const unit = vec3.normalize(vec3.create(), toward) as [number, number, number];
    return onMap(sunView(middle, unit, reach), [x, y, 0]).every((part) => part >= 0 && part <= 1);
  };

  it.each([4000, 6000, 8000, 10_000, 14_000])(
    "is on the ground for a camera %i over it that looks at the air",
    (height) => {
      // As a flight leaves it: at a point 4000 ahead, whose ground is far below (`MapView.fly`).
      const pitch = 0.33;
      const [ahead, down] = [4000 * Math.cos(pitch), 4000 * Math.sin(pitch)];
      const seen = { x: 0, y: ahead, z: height - down, distance: 4000, yaw: 0, pitch };
      expect(eye(seen)[2]).toBeCloseTo(height, 0);
      // The ground from the lower edge of the view up to its middle, as far as shadows reach from there.
      const bottom = height / Math.tan(pitch + Math.PI / 6);
      const { reach } = shadowed(seen, 0, mapOf(480));
      for (const y of [bottom, bottom + reach / 2, bottom + reach])
        expect(isSunlit([0, y], seen, mapOf(480))).toBe(true);
    },
  );

  it.each([64, 256, 320, 416, 480])("is all of a map of %i tiles seen whole", (tiles) => {
    const all = mapOf(tiles);
    const seen = framed({ ...view, pitch: (56 * Math.PI) / 180 }, all, 16 / 9);
    // Reforged's sun stands lower than Definitive Edition's.
    for (const toward of [
      [-0.24, -0.41, 0.88],
      [-0.51, -0.51, 0.69],
    ] as [number, number, number][])
      for (const x of [all.left, 0, all.right])
        for (const y of [all.bottom, 0, all.top])
          expect(isSunlit([x, y], { ...seen, z: 0 }, all, toward)).toBe(true);
  });
});
