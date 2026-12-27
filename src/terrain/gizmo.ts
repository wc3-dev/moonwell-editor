/**
 * The gizmo over the things chosen, as Godot's looks (mdlsvensson, 2026-12-25), with the parts of the tool in hand (2026-12-27).
 * Move has an arrow along each axis of the map and a square between the level ones that moves both ways, Rotate a ring round each
 * axis, of which the half toward the camera shows, and Scale a handle along each axis of the thing's own and one for all in the
 * middle. It is at the middle of the things, and as large on the screen from anywhere. Here is where its parts are on the view,
 * which of them is at a point, and what a drag of one does (hands/gizmo.svelte.ts has the rest).
 */
import type { TurnAxis } from "../bridge/index.ts";
import type { At, MapView } from "../mapView/index.ts";
import type { Change, Sizing, Way } from "./change.ts";

/** What a gizmo does: the tools that have one. */
export type GizmoMode = "move" | "rotate" | "scale";
/** The arrows: along x, the east, along y, the north, and up. */
export type Arrow = "x" | "y" | "z";
/** The rings, by the axis they go round: `up` turns, the others tilt. */
export type Ring = TurnAxis;
/** What makes a thing larger along one of its own axes, or along all. */
export type Handle = "sizeX" | "sizeY" | "sizeZ" | "size";
/** The parts to drag. `xy` is the square. */
export type GizmoPart = Arrow | "xy" | Ring | Handle;

/** Which parts it has, and how they are. */
export type GizmoLook =
  /** `rises`: whether it has the arrow up. */
  | { mode: "move"; rises: boolean }
  /** `tilts`: whether it has the rings that tilt. `turning`: the ring that is held. */
  | { mode: "rotate"; tilts: boolean; turning?: Turning | null }
  /** `axes`: where those of the thing point. `size`: how much larger it is by now, while a handle is held. */
  | { mode: "scale"; axes: readonly Way[]; size?: Sizing | null };

/** The gizmo's middle on the map. */
export type Pivot = readonly [x: number, y: number, z: number];

/** A point of the view in the page's pixels, from its top left; or one of the map, from the gizmo's middle. */
type Point = readonly [x: number, y: number];

/**
 * Where the parts are on the view: the lines of the arrows and the handles, the corners of the squares, and points along the
 * rings, none for one that is not there.
 */
export type GizmoShape = Record<GizmoPart, readonly Point[]> & {
  /** What is at the end of the lines: the head of an arrow, by a side, the tip and the other side, or the box of a handle. */
  ends: Partial<Record<GizmoPart, readonly Point[]>>;
  middle: Point;
  /** How far from the middle the circle around the rings is, which does nothing; 0 for none. */
  around: number;
  /** While it turns, from where the drag began to the middle and to where it is; else nothing. */
  turned: readonly Point[];
};

/** A ring that is held: the angles at which its drag began and is now, in radians. */
export type Turning = { ring: Ring; from: number; to: number };

/** How far the rings are from the middle, in pixels. The rest are shares of that, as Godot has them. */
const radius = 84;
const length = 1.27;
const square = { near: 0.3, far: 0.52 };
const around = 1.14;
/** How long the head of an arrow is, in pixels, and half as wide. */
const head = { length: 24, half: 7.5 };
/** Half as wide as the box of a handle, and as the one in the middle, in pixels. */
const box = { end: 5.5, middle: 7 };
/**
 * How long the line up is to the others. The game's camera looks north, where one as long would end where the one to the north
 * does, and hide it.
 */
const upright = 0.7;
/** A line that is shorter on the view than this points at the camera, and is left out. */
const leastLine = 16;
/** How much nearer to the mouse one of two lines has to be, in pixels, to be held in place of the one on top. */
const clearly = 2;
const sides = 72;

/**
 * How near a line the mouse holds it, the square's edge, and the middle, which moves both ways as the square does, in pixels:
 * what can be held is wider than what is seen.
 */
const reach = { line: 7, edge: 3, middle: 9 };

/** What a drag goes by with Ctrl held, in the map's units, in radians, and in times the size. */
const steps = { move: 64, rise: 16, turn: Math.PI / 12, size: 0.1 };

/** Of the three axes, east, north and up, the two a ring lies along: from the first to the second it turns counter-clockwise. */
const along = { up: [0, 1], east: [1, 2], north: [2, 0] } as const satisfies Record<Ring, Point>;
/** The axis it goes round. */
const about = { up: 2, east: 0, north: 1 } as const satisfies Record<Ring, number>;
const ways = { x: [1, 0, 0], y: [0, 1, 0], z: [0, 0, 1] } as const satisfies Record<Arrow, Way>;
/** The axes of the thing that a handle makes it larger along. */
const sizes = { sizeX: [0], sizeY: [1], sizeZ: [2], size: [0, 1, 2] } as const satisfies Record<
  Handle,
  readonly number[]
>;
/** The parts that are lines from the middle. */
const lines = ["x", "y", "z", "sizeX", "sizeY", "sizeZ"] as const satisfies GizmoPart[];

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

/** The gizmo as a view sees it; null where some of it is behind the camera. */
export function shapeOf(view: Sight, pivot: Pivot, look: GizmoLook): GizmoShape | null {
  const far = radius * view.unitsPerPixel(pivot);
  if (far <= 0) return null;
  const onCanvas = view.onCanvas();
  let whole = true;
  const on = ([x, y, z]: Pivot): Point => {
    const at = onCanvas(pivot[0] + x, pivot[1] + y, pivot[2] + z);
    whole &&= at !== null;
    return at ?? [0, 0];
  };
  const middle = on([0, 0, 0]);
  const shape: GizmoShape = { ...noParts, ends: {}, middle, around: 0, turned: [] };
  const toward = towardEye(view, pivot);
  if (look.mode === "move") addArrows(shape, look.rises, far, on);
  else if (look.mode === "rotate") addRings(shape, look, far, on, toward);
  else addHandles(shape, look, far, on);
  return whole ? shape : null;
}

const noParts: Record<GizmoPart, readonly Point[]> = {
  ...{ x: [], y: [], z: [], xy: [] },
  ...{ up: [], east: [], north: [] },
  ...{ sizeX: [], sizeY: [], sizeZ: [], size: [] },
};

/** Gives where a point from the gizmo's middle is on the view. */
type On = (at: Pivot) => Point;

/** The point some way along an axis. */
const pointAlong = ([x, y, z]: Way, far: number): Pivot => [x * far, y * far, z * far];

const longOf = ([from, to]: readonly Point[]): number =>
  from && to ? Math.hypot(to[0] - from[0], to[1] - from[1]) : 0;

/**
 * The lines there are, the one on top last: the shorter of two that lie over each other, so that both can be seen and held. The
 * game's camera looks north, and has the arrow up over the one to the north.
 */
export const linesOf = (shape: GizmoShape) =>
  lines
    .filter((part) => shape[part].length > 0)
    .toSorted((one, other) => longOf(shape[other]) - longOf(shape[one]));

/** The line from the middle to a point of the view, if it is long enough to see and to hold. */
const lineTo = (from: Point, to: Point): readonly Point[] =>
  longOf([from, to]) < leastLine ? [] : [from, to];

function addArrows(shape: GizmoShape, rises: boolean, far: number, on: On): void {
  for (const arrow of ["x", "y", ...(rises ? (["z"] as const) : [])] as const) {
    const long = length * far * (arrow === "z" ? upright : 1);
    const [from, to] = lineTo(shape.middle, on(pointAlong(ways[arrow], long)));
    if (!from || !to) continue;
    shape[arrow] = [from, to];
    shape.ends[arrow] = headOf(from, to);
  }
  const { near, far: wide } = square;
  const level = (x: number, y: number) => on([x * far, y * far, 0]);
  shape.xy = [level(near, near), level(wide, near), level(wide, wide), level(near, wide)];
}

function addRings(
  shape: GizmoShape,
  { tilts, turning = null }: Extract<GizmoLook, { mode: "rotate" }>,
  far: number,
  on: On,
  toward: readonly number[],
): void {
  for (const ring of ["up", ...(tilts ? (["east", "north"] as const) : [])] as const) {
    shape[ring] = anglesOf(ring, toward).map((at) => on(onRing(ring, far)(at)));
  }
  shape.around = radius * around;
  if (!turning) return;
  const held = onRing(turning.ring, far);
  shape.turned = [on(held(turning.from)), shape.middle, on(held(turning.to))];
}

function addHandles(
  shape: GizmoShape,
  { axes, size = null }: Extract<GizmoLook, { mode: "scale" }>,
  far: number,
  on: On,
): void {
  const from = shape.middle;
  for (const handle of ["sizeX", "sizeY", "sizeZ"] as const) {
    const [axis] = sizes[handle];
    const long = far * (handle === "sizeZ" ? upright : 1);
    const end = on(pointAlong(axes[axis] ?? ways.x, long * (size?.[axis] ?? 1)));
    // One that is held goes with the mouse, however near the middle that is.
    const line = size ? [from, end] : lineTo(from, end);
    shape[handle] = line;
    if (line.length > 0) shape.ends[handle] = boxAt(end, box.end);
  }
  shape.size = boxAt(shape.middle, box.middle);
}

const boxAt = ([x, y]: Point, half: number): readonly Point[] => [
  [x - half, y - half],
  [x + half, y - half],
  [x + half, y + half],
  [x - half, y + half],
];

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
  const { xy, size, middle, ends } = shape;
  const [corner] = xy;
  const edges = piecesOf(corner ? [...xy, corner] : xy);
  const farFromAny = (pieces: readonly [Point, Point][]) =>
    Math.min(Infinity, ...pieces.map(([from, to]) => farFrom(from, to, at)));
  // On the same side of all of the square's edges. Seen from its own level it is a line, which nothing is in.
  const turns = edges.map(([from, to]) =>
    Math.sign((to[0] - from[0]) * (at[1] - from[1]) - (to[1] - from[1]) * (at[0] - from[0])),
  );
  if (Math.hypot(at[0] - middle[0], at[1] - middle[1]) <= reach.middle) {
    if (size.length > 0) return "size";
    if (corner) return "xy";
  }
  const [side] = turns;
  const isIn = Boolean(side) && turns.every((turn) => turn === side);
  if (isIn || farFromAny(edges) <= reach.edge) return "xy";
  /** The nearest of some parts, if the mouse is near enough to hold it. Of those as near the last, which is on top. */
  const nearest = <Part extends GizmoPart>(parts: readonly Part[], far: (part: Part) => number) => {
    const all = parts.map((part) => ({ part, far: far(part) }));
    const least = Math.min(Infinity, ...all.map((each) => each.far));
    if (least > reach.line) return null;
    return all.findLast((each) => each.far <= least + clearly)?.part ?? null;
  };
  const line = nearest(linesOf(shape), (part) => {
    const [from, to] = shape[part];
    // An arrow goes on to the tip of its head.
    const tip = (part in ways && ends[part]?.[1]) || to;
    return from && tip ? farFrom(from, tip, at) : Infinity;
  });
  return line ?? nearest(["up", "east", "north"], (ring) => farFromAny(piecesOf(shape[ring])));
}

/** Whether a part is a ring. */
export const isRing = (part: GizmoPart): part is Ring => part in about;
/** Whether it makes things larger. */
export const isHandle = (part: GizmoPart): part is Handle => part in sizes;

type Sightline = ReturnType<MapView["ray"]>;

/** Where a line of sight holds the square, from the gizmo's middle on its level. Null where it goes past the horizon. */
export function gripOnLevel({ origin, direction }: Sightline, [x, y, z]: Pivot): Point | null {
  const far = (z - origin[2]) / direction[2];
  if (!Number.isFinite(far) || far <= 0) return null;
  return [origin[0] - x + direction[0] * far, origin[1] - y + direction[1] * far];
}

/**
 * How far along an axis from the gizmo's middle a line of sight holds it: at the point of the axis nearest to the line, so that
 * it can be dragged from any side. Null where the line goes along the axis, or away from it.
 */
export function gripAlong(
  [wayX, wayY, wayZ]: Way,
  { origin, direction }: Sightline,
  [pivotX, pivotY, pivotZ]: Pivot,
): number | null {
  const [x, y, z] = [origin[0] - pivotX, origin[1] - pivotY, origin[2] - pivotZ];
  const [dx, dy, dz] = [direction[0], direction[1], direction[2]];
  const start = x * wayX + y * wayY + z * wayZ;
  const along = dx * wayX + dy * wayY + dz * wayZ;
  const apart = 1 - along ** 2;
  if (apart < 1e-4) return null;
  const middle = x * dx + y * dy + z * dz;
  const at = (start - along * middle) / apart;
  // Not where the line would have to go back.
  return at * along <= middle ? null : at;
}

const stepped = (value: number, step: number, inSteps: boolean) =>
  inSteps ? Math.round(value / step) * step : value;

/** How far a drag moves, by where it held and holds now; with `inSteps` by whole steps. */
export function moveOf(from: Point, to: Point, inSteps: boolean): Change {
  const by = [
    stepped(to[0] - from[0], steps.move, inSteps),
    stepped(to[1] - from[1], steps.move, inSteps),
  ] as const;
  return { by, turn: 0, step: inSteps ? steps.move : undefined };
}

/** How far up a drag of the arrow up goes, by how far along it the mouse held it and does now. */
export const riseOf = (from: number, to: number, inSteps: boolean): Change => ({
  by: [0, 0],
  turn: 0,
  rise: stepped(to - from, steps.rise, inSteps),
});

/** How much larger a handle makes things: `times` along its own axis, or along all. Never to nothing. */
export function sizeOf(handle: Handle, times: number, inSteps: boolean): Change {
  const least = inSteps ? steps.size : 0.01;
  // Whole tenths, not 0.30000000000000004.
  const to = Math.max(least, inSteps ? Math.round(times / steps.size) / (1 / steps.size) : times);
  const axes: readonly number[] = sizes[handle];
  const along = (axis: number) => (axes.includes(axis) ? to : 1);
  return { by: [0, 0], turn: 0, size: [along(0), along(1), along(2)] };
}

/** The pixels a drag of the middle handle goes, to the right or up, to make things about 2.7 times as large. */
const pace = 150;

/** How many times as large a drag of the middle handle makes things, by how far it has gone on the view. */
export const timesOf = ([fromX, fromY]: Point, [toX, toY]: Point): number =>
  Math.exp((toX - fromX - (toY - fromY)) / pace);

/** Which way along the map an arrow is, or along which of its own axes a handle makes a thing larger. */
export const wayOf = (part: Arrow | Exclude<Handle, "size">, axes: readonly Way[]): Way =>
  part in ways ? ways[part as Arrow] : (axes[sizes[part as Handle][0]] ?? ways.x);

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
        : stepped(Math.atan2(Math.sin(to - from), Math.cos(to - from)), steps.turn, inSteps);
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
  const speed = Math.max(way[0] ** 2 + way[1] ** 2, (radius * 0.4) ** 2);
  return {
    from,
    turnTo: (at, inSteps) => {
      const [x, y] = onView(at);
      return stepped(((x - startX) * way[0] + (y - startY) * way[1]) / speed, steps.turn, inSteps);
    },
  };
}
