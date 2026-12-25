// @vitest-environment jsdom
import { describe, expect, it } from "vitest";
import { MapView } from "../mapView/index.ts";
import { changeOf, type GizmoPart, gripOf, type Pivot, partAt, shapeOf } from "./gizmo.ts";

/** Straight down on 0, 0 with the north up, and as the game looks. */
const above = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: Math.PI / 2 };
const game = { ...above, distance: 1650, pitch: (56 * Math.PI) / 180 };
const middle: Pivot = [0, 0, 0];

/** A view of 800 by 600 pixels. */
function viewOf(camera: typeof above): MapView {
  const view = new MapView({
    file: (path) => path,
    moved: () => {},
    changed: () => {},
    touchpad: () => false,
  });
  const { canvas } = view;
  Object.assign(canvas, { width: 800, height: 600 });
  Object.defineProperties(canvas, {
    clientWidth: { value: 800 },
    clientHeight: { value: 600 },
    getBoundingClientRect: { value: () => new DOMRect(0, 0, 800, 600) },
  });
  view.move(camera);
  return view;
}

function shapeIn(camera: typeof above, pivot = middle) {
  const shape = shapeOf(viewOf(camera), pivot);
  if (!shape) throw new Error("No gizmo.");
  return shape;
}

const rounded = (point: readonly [number, number] | undefined) =>
  point?.map((each) => Math.round(each) + 0);

describe("the gizmo on the view", () => {
  it("is as large from anywhere", () => {
    for (const distance of [400, 1000, 9000]) {
      for (const [x, y] of shapeIn({ ...above, distance }).turn) {
        expect(Math.hypot(x - 400, y - 300)).toBeCloseTo(100);
      }
    }
  });

  it("points east and north", () => {
    const { x, y, heads } = shapeIn(above);
    expect([x, y].map((line) => rounded(line[1]))).toEqual([
      [468, 300],
      [400, 232],
    ]);
    expect(rounded(heads.x[1])).toEqual([483, 300]);
    // For who looks east the north is to the left.
    expect(rounded(shapeIn({ ...above, yaw: Math.PI / 2 }).y[1])).toEqual([332, 300]);
  });

  it("is not there behind the camera", () => {
    expect(shapeOf(viewOf({ ...game, pitch: 0 }), [0, -5000, 0])).toBeNull();
  });

  it("shows how far it has turned", () => {
    const turned = shapeOf(viewOf(above), middle, [0, Math.PI / 2])?.turned;
    expect(turned?.map(rounded)).toEqual([
      [500, 300],
      [400, 300],
      [400, 200],
    ]);
  });
});

describe("the part under the mouse", () => {
  const at = (x: number, y: number) => partAt(shapeIn(above), [400 + x, 300 - y]);

  it("is a line it is near to, or the square it is on", () => {
    expect([at(50, 6), at(82, -3), at(50, 8)]).toEqual(["x", "x", null]);
    expect([at(-5, 40), at(2, 80)]).toEqual(["y", "y"]);
    expect([at(31, 31), at(40, 30), at(45, 45)]).toEqual(["xy", "xy", null]);
    expect([at(-95, 0), at(74, 74), at(-60, 60)]).toEqual(["turn", "turn", null]);
    expect([at(0, 0), at(200, 0)]).toEqual([null, null]);
  });
});

describe("holding a part", () => {
  const grip = (part: GizmoPart, camera: typeof above, clientX: number, clientY: number) =>
    gripOf(part, viewOf(camera).ray({ clientX, clientY }), middle);

  it("finds the place under the mouse on the gizmo's level", () => {
    const [x = 0, y = 0] = grip("xy", above, 468, 232) ?? [];
    const unit = viewOf(above).unitsPerPixel();
    expect(x / unit).toBeCloseTo(68, 1);
    expect(y / unit).toBeCloseTo(68, 1);
  });

  it("follows an arrow along its axis alone, from the game's camera and from the side", () => {
    for (const camera of [game, { ...game, pitch: 0.02, z: 60 }]) {
      const [near = [0, 0], far = [0, 0]] = shapeIn(camera).x;
      const [from, to] = [grip("x", camera, ...near), grip("x", camera, ...far)];
      expect(from?.[1]).toBe(0);
      expect((to?.[0] ?? 0) / (from?.[0] ?? 1)).toBeCloseTo(0.68 / 0.14, 1);
    }
  });

  it("holds nothing past the horizon", () => {
    expect(grip("turn", { ...game, pitch: 0.1 }, 400, 0)).toBeNull();
  });
});

describe("a drag", () => {
  it("moves by how far the mouse went, in steps of 64 with Ctrl", () => {
    expect(changeOf("xy", [10, 10], [110, -40], false)).toEqual({ by: [100, -50], turn: 0 });
    const inSteps = { by: [128, -64], turn: 0, step: 64 };
    expect(changeOf("xy", [10, 10], [110, -40], true)).toEqual(inSteps);
  });

  it("turns by the angle between, the short way, in steps of 15 degrees with Ctrl", () => {
    expect(changeOf("turn", [100, 0], [0, 50], false).turn).toBeCloseTo(Math.PI / 2);
    expect(changeOf("turn", [-100, 10], [-100, -10], false).turn).toBeCloseTo(0.199, 2);
    expect(changeOf("turn", [100, 0], [100, 30], true).turn).toBeCloseTo(Math.PI / 12);
  });
});
