// @vitest-environment jsdom
import { describe, expect, it } from "vitest";
import { MapView } from "../mapView/index.ts";
import {
  type GizmoLook,
  gripAlong,
  gripOnLevel,
  holdRing,
  linesOf,
  moveOf,
  type Pivot,
  partAt,
  type Ring,
  riseOf,
  shapeOf,
  sizeOf,
  timesOf,
} from "./gizmo.ts";

/** Straight down on 0, 0 with the north up, and as the game looks. */
const above = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: Math.PI / 2 };
const game = { ...above, distance: 1650, pitch: (56 * Math.PI) / 180 };
const middle: Pivot = [0, 0, 0];

/** A view of 800 by 600 pixels. */
function viewOf(camera: typeof above): MapView {
  const view = new MapView({
    read: async () => null,
    moved: () => {},
    lost: () => {},
    changed: () => {},
    touchpad: () => false,
    flySpeed: () => 1000,
    setFlySpeed: () => {},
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

const moves: GizmoLook = { mode: "move", rises: true };
const turns: GizmoLook = { mode: "rotate", tilts: true };
const level = [
  [1, 0, 0],
  [0, 1, 0],
  [0, 0, 1],
] as const;
const sizes: GizmoLook = { mode: "scale", axes: level };

function shapeIn(camera: typeof above, look: GizmoLook = moves, pivot = middle) {
  const shape = shapeOf(viewOf(camera), pivot, look);
  if (!shape) throw new Error("No gizmo.");
  return shape;
}

const rounded = (point: readonly [number, number] | undefined) =>
  point?.map((each) => Math.round(each) + 0);

describe("the gizmo on the view", () => {
  it("is as large from anywhere", () => {
    for (const distance of [400, 1000, 9000]) {
      for (const [x, y] of shapeIn({ ...above, distance }, turns).up) {
        expect(Math.hypot(x - 400, y - 300)).toBeCloseTo(84);
      }
    }
  });

  it("points east and north", () => {
    const { x, y, ends } = shapeIn(above);
    expect([x, y].map((line) => rounded(line[1]))).toEqual([
      [507, 300],
      [400, 193],
    ]);
    expect(rounded(ends.x?.[1])).toEqual([531, 300]);
    // For who looks east the north is to the left.
    expect(rounded(shapeIn({ ...above, yaw: Math.PI / 2 }).y[1])).toEqual([293, 300]);
  });

  it("points up from the middle, but not at the camera", () => {
    const [from, to] = shapeIn(game).z;
    expect(rounded(from)).toEqual([400, 300]);
    expect(to?.[0]).toBeCloseTo(400);
    expect(to?.[1]).toBeCloseTo(253, 0);
    expect(shapeIn(above).z).toEqual([]);
    expect(shapeIn(game, { mode: "move", rises: false }).z).toEqual([]);
  });

  it("has the shorter of two lines on top, so both can be held: the one up over the one to the north", () => {
    for (const [look, up, north] of [
      [moves, "z", "y"],
      [sizes, "sizeZ", "sizeY"],
    ] as const) {
      const shape = shapeIn(game, look);
      expect(linesOf(shape).filter((part) => part === up || part === north)).toEqual([north, up]);
      // The tip of the arrow, or the end of the handle.
      const [, end = [0, 0]] = look === moves ? (shape.ends.y ?? []) : shape[north];
      expect(partAt(shape, [400, 270])).toBe(up);
      expect(partAt(shape, end)).toBe(north);
      // All of the head shows past the one of the line up.
      expect(shape[north][1]?.[1]).toBeLessThan(shape.ends[up]?.[1]?.[1] ?? 0);
    }
  });

  it("has handles along the axes it is given, which grow with what they hold", () => {
    // A thing that faces north.
    const axes = [level[1], [-1, 0, 0], level[2]] as const;
    const { sizeX, sizeY, size } = shapeIn(above, { mode: "scale", axes });
    expect([sizeX, sizeY].map((line) => rounded(line[1]))).toEqual([
      [400, 216],
      [316, 300],
    ]);
    expect(size.map(rounded)).toContainEqual([393, 293]);
    const grown = shapeIn(above, { mode: "scale", axes, size: [1.5, 0.1, 1] });
    expect([grown.sizeX, grown.sizeY].map((line) => rounded(line[1]))).toEqual([
      [400, 174],
      [392, 300],
    ]);
  });

  it("is not there behind the camera", () => {
    expect(shapeOf(viewOf({ ...game, pitch: 0 }), [0, -5000, 0], moves)).toBeNull();
  });

  it("shows the half of a ring that is toward the camera, and all of one seen from straight above", () => {
    const heights = (ring: Ring, camera: typeof above) =>
      shapeIn(camera, turns)[ring].map(([, y]) => Math.round(y));
    const all = heights("up", above);
    expect([Math.min(...all), Math.max(...all)]).toEqual([216, 384]);
    // From the south, the near half is below the middle.
    const near = heights("up", game);
    expect(Math.min(...near)).toBeGreaterThan(290);
    expect(Math.max(...near)).toBeGreaterThan(360);
    // And the upper half of one that stands across the view.
    expect(Math.min(...heights("north", { ...game, pitch: 0.6 }))).toBeLessThan(230);
  });

  it("has no rings that tilt where nothing can", () => {
    const shape = shapeOf(viewOf(game), middle, { mode: "rotate", tilts: false });
    expect([shape?.east, shape?.north, shape?.up.length]).toEqual([[], [], 73]);
  });

  it("shows how far it has turned", () => {
    const turning = { ring: "up", from: 0, to: Math.PI / 2 } as const;
    const { turned } = shapeIn(above, { mode: "rotate", tilts: false, turning });
    expect(turned.map(rounded)).toEqual([
      [484, 300],
      [400, 300],
      [400, 216],
    ]);
  });
});

describe("the part under the mouse", () => {
  const at = (x: number, y: number, look: GizmoLook = moves) =>
    partAt(shapeIn(above, look), [400 + x, 300 - y]);

  it("is a line it is near to, or the square it is on", () => {
    expect([at(60, 6), at(125, -3), at(60, 10)]).toEqual(["x", "x", null]);
    expect([at(-5, 60), at(2, 120)]).toEqual(["y", "y"]);
    expect([at(34, 34), at(45, 30), at(50, 50)]).toEqual(["xy", "xy", null]);
    expect([at(-59, 59, turns), at(59, -59, turns), at(-45, 45, turns)]).toEqual([
      "up",
      "up",
      null,
    ]);
    expect([at(50, 3, sizes), at(-3, 88, sizes), at(60, 60, sizes)]).toEqual([
      "sizeX",
      "sizeY",
      null,
    ]);
    expect([at(200, 0), at(-30, -10)]).toEqual([null, null]);
  });

  it("is both ways at the middle, where the arrows meet, and all of a size where the handles do", () => {
    expect([at(0, 0), at(5, -5)]).toEqual(["xy", "xy"]);
    expect(at(0, 0, sizes)).toBe("size");
  });

  it("is no square seen from its own level, where nothing is in it", () => {
    const flat = shapeIn({ ...above, pitch: 0 });
    expect([
      partAt(flat, [400, 120]),
      partAt(flat, [30, 300]),
      partAt({ ...flat, xy: [] }, [10, 10]),
    ]).toEqual([null, null, null]);
  });

  it("is the ring nearest to the mouse", () => {
    const shape = shapeIn(game, turns);
    const half = (ring: Ring) => shape[ring][20] ?? [0, 0];
    expect([partAt(shape, half("up")), partAt(shape, half("north"))]).toEqual(["up", "north"]);
  });
});

describe("holding a part", () => {
  const sightOf = (camera: typeof above, clientX: number, clientY: number) =>
    viewOf(camera).ray({ clientX, clientY });

  it("finds the place under the mouse on the gizmo's level", () => {
    const [x = 0, y = 0] = gripOnLevel(sightOf(above, 468, 232), middle) ?? [];
    const unit = viewOf(above).unitsPerPixel();
    expect(x / unit).toBeCloseTo(68, 1);
    expect(y / unit).toBeCloseTo(68, 1);
  });

  it("follows an arrow along its axis alone, from the game's camera and from the side", () => {
    for (const camera of [game, { ...game, pitch: 0.02, z: 60 }]) {
      for (const [arrow, way, long] of [
        ["x", level[0], 1.27],
        ["z", level[2], 1.27 * 0.7],
      ] as const) {
        const [, far = [0, 0]] = shapeIn(camera)[arrow];
        const ring = 84 * viewOf(camera).unitsPerPixel([0, 0, 0]);
        const to = gripAlong(way, sightOf(camera, ...far), middle) ?? 0;
        expect(Math.abs(to / ring - long)).toBeLessThan(0.06);
      }
    }
  });

  it("holds nothing past the horizon, nor an axis it looks along", () => {
    expect(gripOnLevel(sightOf({ ...game, pitch: 0.1 }, 400, 0), middle)).toBeNull();
    expect(gripAlong(level[2], sightOf(above, 400, 300), middle)).toBeNull();
  });
});

describe("a drag", () => {
  it("moves by how far the mouse went, in steps of 64 with Ctrl", () => {
    expect(moveOf([10, 10], [110, -40], false)).toEqual({ by: [100, -50], turn: 0 });
    const inSteps = { by: [128, -64], turn: 0, step: 64 };
    expect(moveOf([10, 10], [110, -40], true)).toEqual(inSteps);
  });

  it("lifts by how far the mouse went up, in steps of 16 with Ctrl", () => {
    expect(riseOf(10, 40, false)).toEqual({ by: [0, 0], turn: 0, rise: 30 });
    expect(riseOf(10, 40, true).rise).toBe(32);
  });

  it("sizes along one axis or all, in tenths with Ctrl, and never to nothing", () => {
    expect(sizeOf("sizeY", 1.26, false).size).toEqual([1, 1.26, 1]);
    expect(sizeOf("size", 1.26, true).size).toEqual([1.3, 1.3, 1.3]);
    expect([sizeOf("sizeX", -2, false).size?.[0], sizeOf("sizeX", -2, true).size?.[0]]).toEqual([
      0.01, 0.1,
    ]);
    expect([timesOf([5, 5], [5, 5]), timesOf([0, 0], [150, 0])]).toEqual([1, Math.E]);
    expect(timesOf([0, 0], [0, -150])).toBeCloseTo(Math.E);
    expect(timesOf([0, 0], [-75, 75])).toBeCloseTo(1 / Math.E);
  });

  it("turns by the angle between, the short way, in steps of 15 degrees with Ctrl", () => {
    const turn = (from: [number, number], to: [number, number], inSteps = false) =>
      turned("up", above, [400 + from[0], 300 - from[1]], [400 + to[0], 300 - to[1]], inSteps);
    expect(turn([100, 0], [0, 50])).toBeCloseTo(Math.PI / 2);
    expect(turn([-100, 10], [-100, -10])).toBeCloseTo(0.199, 2);
    expect(turn([100, 0], [100, 30], true)).toBeCloseTo(Math.PI / 12);
  });

  /** How far a ring turns when the mouse goes from one point of the view to another. */
  function turned(
    ring: Ring,
    camera: typeof above,
    from: readonly [number, number],
    to: readonly [number, number],
    inSteps = false,
  ) {
    const view = viewOf(camera);
    const at = ([clientX, clientY]: readonly [number, number]) => ({ clientX, clientY });
    const held = holdRing(view, ring, middle, at(from), ({ clientX, clientY }) => [
      clientX,
      clientY,
    ]);
    return held?.turnTo(at(to), inSteps) ?? Number.NaN;
  }

  it("tilts by going round a ring that stands, counter-clockwise for who looks against its axis", () => {
    const low = { ...game, pitch: 0.4 };
    // The north's ring from the south: who looks north sees it turn clockwise, up on the left and over to the right.
    const [left, top] = [
      [400 - 84, 300],
      [400, 300 - 77],
    ] as const;
    expect(turned("north", low, left, top)).toBeCloseTo(Math.PI / 2, 1);
    // The east's from the east.
    const east = { ...low, yaw: -Math.PI / 2 };
    expect(turned("east", east, [400 + 84, 300], top)).toBeCloseTo(Math.PI / 2, 1);
  });

  it("tilts along a ring that is seen from the side, by as much as the mouse goes", () => {
    // The game's camera looks north, along the east's ring: up the view it turns away from the camera.
    const turn = turned("east", game, [400, 320], [400, 278]);
    expect(turn).toBeLessThan(-0.4);
    expect(turn).toBeGreaterThan(-0.6);
    expect(turned("east", game, [400, 320], [460, 320])).toBeCloseTo(0);
    expect(turned("east", game, [400, 320], [400, 278], true)).toBeCloseTo(-Math.PI / 6);
  });
});
