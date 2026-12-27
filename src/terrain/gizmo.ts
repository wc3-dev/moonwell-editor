/**
 * The gizmo over the things chosen, as Godot's looks (mdlsvensson, 2026-12-25): an arrow along each level axis of the map, a
 * square between them that moves both ways, and a ring round each axis that turns, of which the half toward the camera shows.
 * What would move them up and down is left out. It is at the middle of the things, and as large on the screen from anywhere.
 * Here is where its parts are on the view, which of them is at a point, and what a drag of one does (hands/gizmo.svelte.ts has
 * the rest).
 */
import type { TurnAxis } from "../bridge/index.ts";
import type { At, MapView } from "../mapView/index.ts";
import type { Change } from "./change.ts";

/** The rings, by the axis they go round: `up` turns, the others tilt. */
export type Ring = TurnAxis;
/** The parts to drag: along x, the east, along y, the north, along both, and round. */
export type GizmoPart = "x" | "y" | "xy" | Ring;

/** The gizmo's middle on the map. */
export type Pivot = readonly [x: number, y: number, z: number];

/** A point of the view in the page's pixels, from its top left; or one of the map, from the gizmo's middle. */
type Point = readonly [x: number, y: number];

/**
 * Where the parts are on the view: the lines of the arrows, the corners of the square, and points along the rings, none for one
 * that is not there.
 */
export type GizmoShape = Record<GizmoPart, readonly Point[]> & {
  /** The heads of the arrows: a side, the tip, the other side. */
  heads: Record<"x" | "y", readonly [Point, Point, Point]>;
  middle: Point;
  /** The circle around it, which does nothing. */
  around: number;
  /** While it turns, from where the drag began to the middle and to where it is; else nothing. */
  turned: readonly Point[];
};

/** A ring that is held: the angles at which its drag began and is now, in radians. */
export type Turning = { ring: Ring; from: number; to: number };

/** How far the rings are from the middle, in pixels. The rest are shares of that, as Godot has them. */
const radius = 84;
const arrow = 1.27;
const square = { near: 0.3, far: 0.52 };
const around = 1.14;
/** How long the head of an arrow is, in pixels, and half as wide. */
const head = { length: 24, half: 7.5 };
const sides = 72;

/**
 * How near a line the mouse holds it, the square's edge, and the middle, which moves both ways as the square does, in pixels:
 * what can be held is wider than what is seen.
 */
const reach = { line: 7, edge: 3, middle: 9 };

/** What a drag goes by with Ctrl held, in the map's units and in radians. */
const steps = { move: 64, turn: Math.PI / 12 };

/** Of the three axes, east, north and up, the two a ring lies along: from the first to the second it turns counter-clockwise. */
const along = { up: [0, 1], east: [1, 2], north: [2, 0] } as const satisfies Record<Ring, Point>;
/** The axis it goes round. */
const about = { up: 2, east: 0, north: 1 } as const satisfies Record<Ring, number>;

type Sight = Pick<MapView, "onCanvas" | "unitsPerPixel" | "eye">;

/** The way from the gizmo's middle to the camera, one long. */
function towardEye({ eye }: Pick<Sight, "eye">, pivot: Pivot): readonly number[] {
  const way = eye.map((each, axis) => each - (pivot[axis] ?? 0));
  const far = Math.hypot(...way) || 1;
  return way.map((each) => each / far);
}

/** Gives where points of a ring are, by their angle, from the gizmo's middle and `far` from it. */
const onRing = (ring: Ring, far: number) => (angle: number) => {
  const [first, second] = along[ring];
  const at: [number, number, number] = [0, 0, 0];
  at[first] = Math.cos(angle) * far;
  at[second] = Math.sin(angle) * far;
  return at;
};

/** The angles of the points along a ring that are toward the camera: all, where it is seen from straight over it. */
function anglesOf(ring: Ring, toward: readonly number[]): number[] {
  const [first, second] = along[ring];
  const [right, ahead] = [toward[first] ?? 0, toward[second] ?? 0];
  const lean = Math.hypot(right, ahead);
  const slack = 0.05;
  const half = lean <= slack ? Math.PI : Math.acos(-slack / lean);
  const nearest = lean <= slack ? 0 : Math.atan2(ahead, right);
  return Array.from({ length: sides + 1 }, (_, side) => nearest + half * ((2 * side) / sides - 1));
}

/**
 * The gizmo as a view sees it; null where some of it is behind the camera.
 * @param tilts Whether it has the rings that tilt.
 * @param turning The ring that is held.
 */
export function shapeOf(
  view: Sight,
  pivot: Pivot,
  tilts: boolean,
  turning: Turning | null = null,
): GizmoShape | null {
  const far = radius * view.unitsPerPixel(pivot);
  if (far <= 0) return null;
  const onCanvas = view.onCanvas();
  const toward = towardEye(view, pivot);
  let whole = true;
  const on = ([x, y, z]: Pivot): Point => {
    const at = onCanvas(pivot[0] + x, pivot[1] + y, pivot[2] + z);
    whole &&= at !== null;
    return at ?? [0, 0];
  };
  const level = (x: number, y: number) => on([x * far, y * far, 0]);
  const ring = (which: Ring) => anglesOf(which, toward).map((at) => on(onRing(which, far)(at)));
  const middle = level(0, 0);
  const [x, y] = [
    [middle, level(arrow, 0)],
    [middle, level(0, arrow)],
  ] as const;
  const { near, far: wide } = square;
  const held = turning && onRing(turning.ring, far);
  const shape: GizmoShape = {
    x,
    y,
    heads: { x: headOf(...x), y: headOf(...y) },
    xy: [level(near, near), level(wide, near), level(wide, wide), level(near, wide)],
    up: ring("up"),
    east: tilts ? ring("east") : [],
    north: tilts ? ring("north") : [],
    middle,
    around: radius * around,
    turned: turning && held ? [on(held(turning.from)), middle, on(held(turning.to))] : [],
  };
  return whole ? shape : null;
}

function headOf([fromX, fromY]: Point, [toX, toY]: Point): readonly [Point, Point, Point] {
  const long = Math.max(Math.hypot(toX - fromX, toY - fromY), 0.001);
  const [x, y] = [(toX - fromX) / long, (toY - fromY) / long];
  const [wideX, wideY] = [-y * head.half, x * head.half];
  return [
    [toX + wideX, toY + wideY],
    [toX + x * head.length, toY + y * head.length],
    [toX - wideX, toY - wideY],
  ];
}

/** Each point of a line with the one after it. */
const piecesOf = (line: readonly Point[]): [Point, Point][] =>
  line.slice(1).map((to, index) => [line[index] ?? to, to]);

function farFrom([fromX, fromY]: Point, [toX, toY]: Point, [x, y]: Point): number {
  const [alongX, alongY] = [toX - fromX, toY - fromY];
  const share = ((x - fromX) * alongX + (y - fromY) * alongY) / (alongX ** 2 + alongY ** 2 || 1);
  const at = Math.min(Math.max(share, 0), 1);
  return Math.hypot(x - fromX - alongX * at, y - fromY - alongY * at);
}

/** The part at a point of the view, the one on top where two are; null for none. */
export function partAt(shape: GizmoShape, at: Point): GizmoPart | null {
  const { x, y, xy, middle, heads } = shape;
  const [corner] = xy;
  const edges = piecesOf(corner ? [...xy, corner] : xy);
  const farFromAny = (pieces: readonly [Point, Point][]) =>
    Math.min(Infinity, ...pieces.map(([from, to]) => farFrom(from, to, at)));
  const isOn = ([from]: readonly Point[], [, tip]: readonly [Point, Point, Point]) =>
    from !== undefined && farFrom(from, tip, at) <= reach.line;
  // On the same side of all of the square's edges. Seen from its own level it is a line, which nothing is in.
  const turns = edges.map(([from, to]) =>
    Math.sign((to[0] - from[0]) * (at[1] - from[1]) - (to[1] - from[1]) * (at[0] - from[0])),
  );
  if (Math.hypot(at[0] - middle[0], at[1] - middle[1]) <= reach.middle) return "xy";
  const [side] = turns;
  const isIn = Boolean(side) && turns.every((turn) => turn === side);
  if (isIn || farFromAny(edges) <= reach.edge) return "xy";
  if (isOn(y, heads.y)) return "y";
  if (isOn(x, heads.x)) return "x";
  // Where rings cross, the one nearest to the mouse.
  const rings = (["up", "east", "north"] as const)
    .map((ring) => ({ ring, far: farFromAny(piecesOf(shape[ring])) }))
    .sort((a, b) => a.far - b.far);
  return rings[0] && rings[0].far <= reach.line ? rings[0].ring : null;
}

/** Whether a part is a ring. */
export const isRing = (part: GizmoPart): part is Ring => part in about;

/**
 * Where a line of sight holds an arrow or the square, from the gizmo's middle: how far along its axis, or where on its level.
 * Null where it goes past the horizon.
 */
export function gripOf(
  part: Exclude<GizmoPart, Ring>,
  { origin, direction }: ReturnType<MapView["ray"]>,
  [pivotX, pivotY, pivotZ]: Pivot,
): Point | null {
  const [x, y, z] = [origin[0] - pivotX, origin[1] - pivotY, origin[2] - pivotZ];
  const [dx, dy, dz] = [direction[0], direction[1], direction[2]];
  if (part === "xy") {
    const far = -z / dz;
    return Number.isFinite(far) && far > 0 ? [x + dx * far, y + dy * far] : null;
  }
  // The point of the axis nearest to the line, so that an arrow can be dragged from any side.
  const [start, along] = part === "x" ? [x, dx] : [y, dy];
  const apart = 1 - along ** 2;
  if (apart < 1e-4) return null;
  const middle = x * dx + y * dy + z * dz;
  const at = (start - along * middle) / apart;
  // Not where the line would have to go back.
  if (at * along <= middle) return null;
  return part === "x" ? [at, 0] : [0, at];
}

/** How far a drag moves, by where it held and holds now; with `inSteps` by whole steps. */
export function moveOf(from: Point, to: Point, inSteps: boolean): Change {
  const stepped = (value: number) =>
    inSteps ? Math.round(value / steps.move) * steps.move : value;
  const by = [stepped(to[0] - from[0]), stepped(to[1] - from[1])] as const;
  return { by, turn: 0, step: inSteps ? steps.move : undefined };
}

/** A ring in the mouse's hand. */
export type Held = {
  /** The angle it was taken hold of at, in radians. */
  from: number;
  /** How far the mouse has turned it from there; null where that cannot be told. With `inSteps` by whole steps. */
  turnTo(at: At, inSteps: boolean): number | null;
};

/** How nearly along its own level a ring may be seen for the mouse to go round it: less, and it is a line on the view. */
const leastOpen = 0.25;

/**
 * Takes hold of a ring. It turns as the mouse goes round it; one seen from the side, by how far the mouse goes along it from
 * where it took hold.
 * @param onView Gives a point of the page in the view's pixels.
 */
export function holdRing(
  view: Sight & Pick<MapView, "ray">,
  ring: Ring,
  pivot: Pivot,
  start: At,
  onView: (at: At) => Point,
): Held | null {
  const axis = about[ring];
  const [first, second] = along[ring];
  const toward = towardEye(view, pivot);
  const stepped = (turn: number, inSteps: boolean) =>
    inSteps ? Math.round(turn / steps.turn) * steps.turn : turn;
  const angleAt = (at: At): number | null => {
    const { origin, direction } = view.ray(at);
    const from = (way: 0 | 1 | 2) => origin[way] - pivot[way];
    const far = -from(axis) / direction[axis];
    if (!Number.isFinite(far) || far <= 0) return null;
    return Math.atan2(from(second) + direction[second] * far, from(first) + direction[first] * far);
  };
  if (Math.abs(toward[axis] ?? 0) >= leastOpen) {
    const from = angleAt(start);
    if (from === null) return null;
    const turnTo = (at: At, inSteps: boolean) => {
      const to = angleAt(at);
      // The short way round.
      return to === null
        ? null
        : stepped(Math.atan2(Math.sin(to - from), Math.cos(to - from)), inSteps);
    };
    return { from, turnTo };
  }
  const onCanvas = view.onCanvas();
  const place = onRing(ring, radius * view.unitsPerPixel(pivot));
  const on = (angle: number): Point => {
    const [x, y, z] = place(angle);
    return onCanvas(pivot[0] + x, pivot[1] + y, pivot[2] + z) ?? [0, 0];
  };
  const [startX, startY] = onView(start);
  const farAt = (angle: number) => {
    const [x, y] = on(angle);
    return Math.hypot(x - startX, y - startY);
  };
  const from = anglesOf(ring, toward).reduce((a, b) => (farAt(b) < farAt(a) ? b : a));
  // The pixels it goes for each radian there. At its ends it goes toward the camera, and hardly any on the view.
  const little = 0.01;
  const [before, after] = [on(from - little), on(from + little)];
  const way = [
    (after[0] - before[0]) / (2 * little),
    (after[1] - before[1]) / (2 * little),
  ] as const;
  const pace = Math.max(way[0] ** 2 + way[1] ** 2, (radius * 0.4) ** 2);
  return {
    from,
    turnTo: (at, inSteps) => {
      const [x, y] = onView(at);
      return stepped(((x - startX) * way[0] + (y - startY) * way[1]) / pace, inSteps);
    },
  };
}
