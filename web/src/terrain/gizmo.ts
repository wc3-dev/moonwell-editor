/**
 * The gizmo over the things chosen: an arrow along each axis of the map, a square between them that moves both ways, and a ring
 * that turns. It lies level at the height the things stand at, and is as large on the screen from anywhere. Here is where its
 * parts are on the view, which of them is at a point, and what a drag of one does (hands/gizmo.svelte.ts has the rest).
 */
import type { MapView } from "../mapView/index.ts";
import type { Change } from "./change.ts";

/** The parts to drag: along x, the east, along y, the north, along both, and round. */
export type GizmoPart = "x" | "y" | "xy" | "turn";

/** The gizmo's middle on the map. */
export type Pivot = readonly [x: number, y: number, z: number];

/** A point of the view in the page's pixels, from its top left; or one of the map, from the gizmo's middle. */
type Point = readonly [x: number, y: number];

/** Where the parts are on the view: the lines of the arrows, the corners of the square, and points around the ring. */
export type GizmoShape = Record<GizmoPart, readonly Point[]> & {
  /** The heads of the arrows: a side, the tip, the other side. */
  heads: Record<"x" | "y", readonly [Point, Point, Point]>;
  /** While it turns, from where the drag began to the middle and to where it is; else nothing. */
  turned: readonly Point[];
};

/** How far the ring is from the middle, in pixels. The rest are shares of that. */
const radius = 100;
const arrow = { from: 0.14, to: 0.68 };
const square = { near: 0.24, far: 0.38 };
/** How long the head of an arrow is, in pixels, and half as wide. */
const head = { length: 15, half: 6.5 };
const sides = 72;

/** How near a line the mouse holds it, and the square's edge, in pixels: what can be held is wider than what is seen. */
const reach = { line: 7, edge: 3 };

/** What a drag goes by with Ctrl held, in the map's units and in radians. */
const steps = { move: 64, turn: Math.PI / 12 };

/**
 * The gizmo as a view sees it; null where some of it is behind the camera.
 * @param turning The angles at which a turn began and is now, in radians.
 */
export function shapeOf(
  view: Pick<MapView, "onCanvas" | "unitsPerPixel">,
  [pivotX, pivotY, z]: Pivot,
  turning: readonly [from: number, to: number] | null = null,
): GizmoShape | null {
  const far = radius * view.unitsPerPixel([pivotX, pivotY, z]);
  if (far <= 0) return null;
  const onCanvas = view.onCanvas();
  let whole = true;
  const on = (x: number, y: number): Point => {
    const at = onCanvas(pivotX + x * far, pivotY + y * far, z);
    whole &&= at !== null;
    return at ?? [0, 0];
  };
  const round = (angle: number) => on(Math.cos(angle), Math.sin(angle));
  const [x, y] = [
    [on(arrow.from, 0), on(arrow.to, 0)],
    [on(0, arrow.from), on(0, arrow.to)],
  ] as const;
  const { near, far: wide } = square;
  const shape: GizmoShape = {
    x,
    y,
    heads: { x: headOf(...x), y: headOf(...y) },
    xy: [on(near, near), on(wide, near), on(wide, wide), on(near, wide)],
    turn: Array.from({ length: sides }, (_, side) => round((side / sides) * Math.PI * 2)),
    turned: turning ? [round(turning[0]), on(0, 0), round(turning[1])] : [],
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

/** Each corner with the one after it, and the last with the first. */
const edgesOf = (corners: readonly Point[]): [Point, Point][] =>
  corners.map((corner, index) => [corner, corners[(index + 1) % corners.length] ?? corner]);

function farFrom([fromX, fromY]: Point, [toX, toY]: Point, [x, y]: Point): number {
  const [alongX, alongY] = [toX - fromX, toY - fromY];
  const share = ((x - fromX) * alongX + (y - fromY) * alongY) / (alongX ** 2 + alongY ** 2 || 1);
  const at = Math.min(Math.max(share, 0), 1);
  return Math.hypot(x - fromX - alongX * at, y - fromY - alongY * at);
}

/** The part at a point of the view, the one on top where two are; null for none. */
export function partAt({ x, y, xy, turn, heads }: GizmoShape, at: Point): GizmoPart | null {
  const isBy = (edges: readonly [Point, Point][], most: number) =>
    edges.some(([from, to]) => farFrom(from, to, at) <= most);
  const isOn = ([from]: readonly Point[], [, tip]: readonly [Point, Point, Point]) =>
    from !== undefined && farFrom(from, tip, at) <= reach.line;
  // On the same side of all of the square's edges.
  const turns = edgesOf(xy).map(([from, to]) =>
    Math.sign((to[0] - from[0]) * (at[1] - from[1]) - (to[1] - from[1]) * (at[0] - from[0])),
  );
  if (new Set(turns).size === 1 || isBy(edgesOf(xy), reach.edge)) return "xy";
  if (isOn(y, heads.y)) return "y";
  if (isOn(x, heads.x)) return "x";
  return isBy(edgesOf(turn), reach.line) ? "turn" : null;
}

/**
 * Where a line of sight holds a part, from the gizmo's middle: how far along its axis, or where on its level. Null where it goes
 * past the horizon.
 */
export function gripOf(
  part: GizmoPart,
  { origin, direction }: ReturnType<MapView["ray"]>,
  [pivotX, pivotY, pivotZ]: Pivot,
): Point | null {
  const [x, y, z] = [origin[0] - pivotX, origin[1] - pivotY, origin[2] - pivotZ];
  const [dx, dy, dz] = [direction[0], direction[1], direction[2]];
  if (part === "xy" || part === "turn") {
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

/** What a drag of a part does, by where it was held and is held now; with `inSteps` by whole steps. */
export function changeOf(part: GizmoPart, from: Point, to: Point, inSteps: boolean): Change {
  const stepped = (value: number, step: number) =>
    inSteps ? Math.round(value / step) * step : value;
  if (part !== "turn") {
    const [x, y] = [to[0] - from[0], to[1] - from[1]];
    const by = [stepped(x, steps.move), stepped(y, steps.move)] as const;
    return { by, turn: 0, step: inSteps ? steps.move : undefined };
  }
  const turn = Math.atan2(from[0] * to[1] - from[1] * to[0], from[0] * to[0] + from[1] * to[1]);
  return { by: [0, 0], turn: stepped(turn, steps.turn) };
}
