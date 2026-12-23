/**
 * The gizmo over the things chosen: an arrow along each axis of the map, a square between them that moves both ways, and
 * a ring that turns. It lies level at the height the things stand on and keeps its size on the screen. Gizmo.svelte draws
 * it over the map; here is where its parts are on the screen, and what a drag of one does.
 */
import { mat4, vec4 } from "gl-matrix";
import { matrices, ray, type View } from "./camera.ts";
import type { PlacedThing } from "./scene.ts";

/** The parts that can be dragged: along x (east), along y (north), both, and round. */
export type Handle = "x" | "y" | "xy" | "turn";

/** The gizmo's middle on the map. */
export type Pivot = readonly [x: number, y: number, z: number];

/** The parts' outlines on the screen, as SVG paths in the canvas's CSS pixels. */
export type GizmoShape = Record<Handle, string> & {
  /** The arrows' heads. */
  heads: Record<"x" | "y", string>;
  /** While it turns: from the middle to where the drag began, and to where it is. */
  turned: string;
};

/** The ring's radius in pixels; the rest are shares of it. */
const radius = 100;
const arrow = { from: 0.14, to: 0.68 };
const square = { near: 0.24, far: 0.38 };
/** An arrow's head in pixels: how long, and half as wide. */
const head = { length: 15, half: 6.5 };
const sides = 72;

/** What a drag snaps to while Ctrl is held: the arrow keys' step, and a turn in degrees. */
const step = 64;
const turnStep = 15;

type Point = readonly [number, number];

const path = (points: readonly Point[], closed: boolean) =>
  `M${points.map(([x, y]) => `${x.toFixed(1)} ${y.toFixed(1)}`).join("L")}${closed ? "Z" : ""}`;

/**
 * The gizmo at `pivot` as `view` sees it on a canvas of `width` by `height`; null when its middle is behind the camera or
 * a part of it is. `turn` is the angles a turn under way began at and is at, in radians.
 */
export function gizmoShape(
  view: View,
  width: number,
  height: number,
  pivot: Pivot,
  turn: Point | null = null,
): GizmoShape | null {
  if (width <= 0 || height <= 0) return null;
  const { view: look, projection } = matrices(view, width, height);
  const matrix = mat4.multiply(mat4.create(), projection, look);
  const clip = (x: number, y: number) =>
    vec4.transformMat4(vec4.create(), [x, y, pivot[2], 1], matrix);
  const depth = clip(pivot[0], pivot[1])[3];
  if (depth <= 0) return null;
  // The projection's second number is what a unit at a depth of 1 is of half the canvas.
  const reach = (radius * 2 * depth) / (projection[5] * height);
  let behind = false;
  const on = (x: number, y: number): Point => {
    const at = clip(pivot[0] + x * reach, pivot[1] + y * reach);
    behind ||= at[3] <= 0;
    return [((at[0] / at[3] + 1) / 2) * width, ((1 - at[1] / at[3]) / 2) * height];
  };
  const round = (angle: number) => on(Math.cos(angle), Math.sin(angle));
  const pointed = (x: number, y: number) => {
    const [from, to] = [on(x * arrow.from, y * arrow.from), on(x * arrow.to, y * arrow.to)];
    const [dx, dy] = [to[0] - from[0], to[1] - from[1]];
    const long = Math.max(Math.hypot(dx, dy), 0.001);
    const [ux, uy] = [dx / long, dy / long];
    const tip: Point = [to[0] + ux * head.length, to[1] + uy * head.length];
    const [wx, wy] = [-uy * head.half, ux * head.half];
    return {
      line: path([from, to], false),
      head: path([[to[0] + wx, to[1] + wy], tip, [to[0] - wx, to[1] - wy]], true),
    };
  };
  const [x, y] = [pointed(1, 0), pointed(0, 1)];
  const { near, far } = square;
  const shape: GizmoShape = {
    x: x.line,
    y: y.line,
    heads: { x: x.head, y: y.head },
    xy: path([on(near, near), on(far, near), on(far, far), on(near, far)], true),
    turn: path(
      Array.from({ length: sides }, (_, side) => round((side / sides) * Math.PI * 2)),
      true,
    ),
    turned: turn ? path([round(turn[0]), on(0, 0), round(turn[1])], false) : "",
  };
  return behind ? null : shape;
}

/** Where things stand together: the middle of the box round them, as the app turns them about. */
export function middleOf(things: readonly PlacedThing[]): [number, number] {
  const middle = (values: number[]) =>
    (values.reduce((a, b) => Math.min(a, b)) + values.reduce((a, b) => Math.max(a, b))) / 2;
  return [middle(things.map((thing) => thing.x)), middle(things.map((thing) => thing.y))];
}

/**
 * Where the mouse at a pixel holds a part: how far along its axis from the pivot, or where on the pivot's level; null
 * where it points past the horizon.
 */
export function grabbed(
  handle: Handle,
  view: View,
  width: number,
  height: number,
  px: number,
  py: number,
  pivot: Pivot,
): [number, number] | null {
  const { origin, direction } = ray(view, width, height, px, py);
  const [dx, dy, dz] = [direction[0], direction[1], direction[2]];
  const [ox, oy, oz] = [origin[0] - pivot[0], origin[1] - pivot[1], origin[2] - pivot[2]];
  if (handle === "x" || handle === "y") {
    // The point of the axis nearest the ray, so an arrow can be dragged from any angle.
    const along = handle === "x" ? dx : dy;
    const apart = 1 - along * along;
    if (apart < 1e-4) return null;
    const start = handle === "x" ? ox : oy;
    const at = (start - along * (ox * dx + oy * dy + oz * dz)) / apart;
    // How far down the ray that point is.
    if (at * along - (ox * dx + oy * dy + oz * dz) <= 0) return null;
    return handle === "x" ? [at, 0] : [0, at];
  }
  const far = -oz / dz;
  return Number.isFinite(far) && far > 0 ? [ox + dx * far, oy + dy * far] : null;
}

/** What a drag of a part from one place to another does: how far it moves, or how far it turns in radians. */
export function dragged(
  handle: Handle,
  from: readonly [number, number],
  to: readonly [number, number],
  snaps: boolean,
): { by: [number, number]; turn: number } {
  if (handle === "turn") {
    const turn = Math.atan2(from[0] * to[1] - from[1] * to[0], from[0] * to[0] + from[1] * to[1]);
    const unit = (turnStep * Math.PI) / 180;
    return { by: [0, 0], turn: snaps ? Math.round(turn / unit) * unit : turn };
  }
  const snapped = (value: number) => (snaps ? Math.round(value / step) * step : value);
  return { by: [snapped(to[0] - from[0]), snapped(to[1] - from[1])], turn: 0 };
}

/** A thing turned about a point with others, or where it stands when it is alone. */
export function turnedAbout(
  thing: PlacedThing,
  middle: readonly [number, number],
  turn: number,
): PlacedThing {
  const [x, y] = [thing.x - middle[0], thing.y - middle[1]];
  const [sin, cos] = [Math.sin(turn), Math.cos(turn)];
  return {
    ...thing,
    x: middle[0] + x * cos - y * sin,
    y: middle[1] + x * sin + y * cos,
    facing: thing.facing + turn,
  };
}
