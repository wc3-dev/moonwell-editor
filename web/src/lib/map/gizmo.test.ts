import { describe, expect, it } from "vitest";
import type { View } from "./camera.ts";
import { dragged, gizmoShape, grabbed, middleOf, type Pivot, turnedAbout } from "./gizmo.ts";
import type { PlacedThing } from "./scene.ts";

/** Straight down on 0, 0, north up. */
const above: View = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: Math.PI / 2 };
/** As the game looks. */
const game: View = { ...above, distance: 1650, pitch: (56 * Math.PI) / 180 };
const middle: Pivot = [0, 0, 0];
const thing = (x: number, y: number, facing = 0) => ({ x, y, facing }) as PlacedThing;

const points = (path = "") =>
  [...path.matchAll(/(-?[\d.]+) (-?[\d.]+)/g)].map(([, x, y]) => [Number(x), Number(y)] as const);

describe("the gizmo on the screen", () => {
  it("keeps its size at any distance", () => {
    for (const distance of [400, 1000, 9000]) {
      const ring = points(gizmoShape({ ...above, distance }, 800, 600, middle)?.turn);
      for (const [x, y] of ring) expect(Math.hypot(x - 400, y - 300)).toBeCloseTo(100, 0);
    }
  });

  it("points east and north", () => {
    const shape = gizmoShape(above, 800, 600, middle);
    const [, east] = points(shape?.x);
    const [, north] = points(shape?.y);
    expect(east).toEqual([468, 300]);
    expect(north).toEqual([400, 232]);
    // Turned to look east, north is to the left.
    const [, left] = points(gizmoShape({ ...above, yaw: Math.PI / 2 }, 800, 600, middle)?.y);
    expect(left).toEqual([332, 300]);
  });

  it("is not there behind the camera or on a canvas of no size", () => {
    expect(gizmoShape({ ...game, pitch: 0 }, 800, 600, [0, -5000, 0])).toBeNull();
    expect(gizmoShape(above, 0, 0, middle)).toBeNull();
  });
});

describe("holding a part", () => {
  it("finds the place under the mouse on the pivot's level", () => {
    const [x, y] = grabbed("xy", above, 800, 600, 468, 232, middle) ?? [];
    // 100 pixels are this many units here.
    const unit = (2 * 1000 * Math.tan(Math.PI / 6)) / 600;
    expect(x).toBeCloseTo(68 * unit, 1);
    expect(y).toBeCloseTo(68 * unit, 1);
  });

  it("follows an arrow along its axis only, from the game's camera and from the side", () => {
    for (const view of [game, { ...game, pitch: 0.02, z: 60 }]) {
      const shape = gizmoShape(view, 800, 600, middle);
      const [near, far] = points(shape?.x);
      const at = (point: readonly [number, number] | undefined) =>
        grabbed("x", view, 800, 600, point?.[0] ?? 0, point?.[1] ?? 0, middle);
      const [from, to] = [at(near), at(far)];
      expect(from?.[1]).toBe(0);
      // The arrow's own ends, 0.14 and 0.68 of the ring's radius.
      expect((to?.[0] ?? 0) / (from?.[0] ?? 1)).toBeCloseTo(0.68 / 0.14, 0);
    }
  });

  it("holds nothing past the horizon", () => {
    expect(grabbed("turn", { ...game, pitch: 0.1 }, 800, 600, 400, 0, middle)).toBeNull();
  });
});

describe("a drag", () => {
  it("moves by how far the mouse went, in steps of 64 when it snaps", () => {
    expect(dragged("xy", [10, 10], [110, -40], false)).toEqual({ by: [100, -50], turn: 0 });
    expect(dragged("xy", [10, 10], [110, -40], true).by).toEqual([128, -64]);
  });

  it("turns by the angle between, the short way, in steps of 15 degrees when it snaps", () => {
    expect(dragged("turn", [100, 0], [0, 50], false).turn).toBeCloseTo(Math.PI / 2);
    expect(dragged("turn", [-100, 10], [-100, -10], false).turn).toBeCloseTo(0.199, 2);
    expect(dragged("turn", [100, 0], [100, 30], true).turn).toBeCloseTo(Math.PI / 12);
  });

  it("turns several things about the middle of the box round them", () => {
    const things = [thing(0, 0), thing(10, 0), thing(100, 0, 1)];
    expect(middleOf(things)).toEqual([50, 0]);
    const turned = turnedAbout(thing(100, 0, 1), [50, 0], Math.PI / 2);
    expect(turned.x).toBeCloseTo(50);
    expect(turned.y).toBeCloseTo(50);
    expect(turned.facing).toBeCloseTo(1 + Math.PI / 2);
  });
});
