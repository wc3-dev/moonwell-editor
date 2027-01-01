/**
 * The camera: it looks at a point from a distance, turned by its yaw (0 looks north, a quarter turn east)
 * and tilted down by its pitch (a quarter turn is straight down). Moving it is pure: each move gives a new view.
 */
import { mat3, mat4, vec3, vec4 } from "gl-matrix";
import type { MapRect } from "../bridge/index.ts";

/**
 * Where the camera looks (x, y, z), from how far, and its yaw and pitch in radians. Only one of the map's cameras leans aside: what it
 * sees goes round against the clock by its roll.
 */
export type View = {
  x: number;
  y: number;
  z: number;
  distance: number;
  yaw: number;
  pitch: number;
  roll?: number;
};

/** What a camera sees through: how wide from top to bottom, and from how near, by how far away what it looks at is. */
export type Lens = { fieldOfView: number; near(distance: number): number };

/** The field of view from top to bottom; World Editor's is not measured. */
const fieldOfView = Math.PI / 3;
/** The game's near plane from its own distance on, nearer as the camera is, so nothing close by is cut off. */
const onMap: Lens = {
  fieldOfView,
  near: (distance) => Math.min(Math.max(distance / 16, 12), 100),
};
const far = 60000;
const closest = 200;
const furthest = 20000;
/** The pitch stays between straight up and straight down, as Blender's does, short of the poles. */
const steepest = Math.PI / 2 - 0.001;

/** The direction the camera looks in, and its up. */
function axes(view: View): { forward: vec3; up: vec3 } {
  const { yaw, pitch, roll = 0 } = view;
  const forward = vec3.fromValues(
    Math.sin(yaw) * Math.cos(pitch),
    Math.cos(yaw) * Math.cos(pitch),
    -Math.sin(pitch),
  );
  // Square to the forward direction, so looking straight down still has an up: the way the camera faces.
  const up = vec3.fromValues(
    Math.sin(yaw) * Math.sin(pitch),
    Math.cos(yaw) * Math.sin(pitch),
    Math.cos(pitch),
  );
  if (roll) {
    const right = vec3.cross(vec3.create(), forward, up);
    vec3.scale(up, up, Math.cos(roll));
    vec3.scaleAndAdd(up, up, right, Math.sin(roll));
  }
  return { forward, up };
}

/** The camera's place. */
export function eye(view: View): vec3 {
  const { forward } = axes(view);
  return vec3.scaleAndAdd(vec3.create(), [view.x, view.y, view.z], forward, -view.distance);
}

/** The camera's axes, by which what faces it turns: toward it, to its right and up. */
export function towardCamera(view: View): mat3 {
  const { forward, up } = axes(view);
  const back = vec3.negate(vec3.create(), forward);
  const right = vec3.cross(vec3.create(), forward, up);
  return mat3.fromValues(...parts(back), ...parts(right), ...parts(up));
}

const parts = (v: vec3): [number, number, number] => [v[0] ?? 0, v[1] ?? 0, v[2] ?? 0];

/** The matrix that puts what a camera sees, the map's without another lens, on a canvas of `width` by `height`. */
export function viewProjection(view: View, width: number, height: number, lens = onMap): mat4 {
  const look = mat4.lookAt(mat4.create(), eye(view), [view.x, view.y, view.z], axes(view).up);
  const projection = mat4.perspective(
    mat4.create(),
    lens.fieldOfView,
    width / Math.max(height, 1),
    lens.near(view.distance),
    // From Home's distance a large map's far edge lies past `far`.
    Math.max(far, view.distance * 2),
  );
  return mat4.multiply(projection, projection, look);
}

/**
 * How many of the map's units a pixel is as far away as a point, the one looked at without another, on a canvas `height` pixels
 * high; none or fewer behind the camera.
 */
export function unitsPerPixel(
  view: View,
  height: number,
  point: readonly [x: number, y: number, z: number] = [view.x, view.y, view.z],
): number {
  const { forward } = axes(view);
  const away = vec3.dot(vec3.subtract(vec3.create(), point, eye(view)), forward);
  return (2 * away * Math.tan(fieldOfView / 2)) / Math.max(height, 1);
}

/** The ray from the camera through the pixel at `px`, `py` (from the canvas's top left). */
export function ray(
  view: View,
  width: number,
  height: number,
  px: number,
  py: number,
): { origin: vec3; direction: vec3 } {
  const inverse = mat4.invert(mat4.create(), viewProjection(view, width, height));
  const x = (2 * px) / width - 1;
  const y = 1 - (2 * py) / height;
  const unproject = (z: number) => {
    const point = vec4.transformMat4(vec4.create(), [x, y, z, 1], inverse);
    const w = point[3] ?? 1;
    return vec3.fromValues((point[0] ?? 0) / w, (point[1] ?? 0) / w, (point[2] ?? 0) / w);
  };
  const origin = unproject(-1);
  const direction = vec3.normalize(
    vec3.create(),
    vec3.subtract(vec3.create(), unproject(1), origin),
  );
  return { origin, direction };
}

/** The view moved along the ground: `right` to the right on the screen, `ahead` up on it. */
export function panned(view: View, right: number, ahead: number): View {
  const way = view.yaw + (view.roll ?? 0);
  const sin = Math.sin(way);
  const cos = Math.cos(way);
  return { ...view, x: view.x + right * cos + ahead * sin, y: view.y - right * sin + ahead * cos };
}

/** The view without its roll: one that is turned stands upright. */
function upright({ x, y, z, distance, yaw, pitch }: View): View {
  return { x, y, z, distance, yaw, pitch };
}

/** What the distance becomes with each step nearer. */
const nearer = 0.88;

/** The view nearer by `steps` (a wheel's notch is one), or further for fewer than none. */
export function zoomed(view: View, steps: number): View {
  const distance = Math.max(view.distance * nearer ** steps, Math.min(closest, view.distance));
  return { ...view, distance: Math.min(distance, Math.max(furthest, view.distance)) };
}

/** The same for a view that looks at no ground, which goes on past the point it looks at. */
export function advanced(view: View, steps: number): View {
  return flown(view, { right: 0, ahead: view.distance * (1 - nearer ** steps), up: 0 });
}

/** The view turned by `yaw` and tilted by `pitch`, in radians, and upright. */
export function turned(view: View, yaw: number, pitch: number): View {
  return {
    ...upright(view),
    yaw: view.yaw + yaw,
    pitch: Math.min(Math.max(view.pitch + pitch, -steepest), Math.PI / 2),
  };
}

/** How low an orbit takes the camera, which is no lower than where it is already: it stays over the ground. */
const lowest = 0.03;

/**
 * The view after a drag of `dx`, `dy` pixels that turns it round a point, or what it looks at without one, as Blender orbits:
 * what is near goes with the mouse, and down tilts it toward the top. The point stays where it is on the screen.
 */
export function orbited(
  view: View,
  dx: number,
  dy: number,
  round?: readonly [x: number, y: number, z: number],
): View {
  const to = turned(view, dx * 0.005, dy * 0.005);
  to.pitch = Math.max(to.pitch, Math.min(view.pitch, lowest));
  if (!round) return to;
  // Where the eye is from that point, by the camera's own axes.
  const from = vec3.subtract(vec3.create(), eye(view), round);
  vec3.transformMat3(from, from, mat3.transpose(mat3.create(), towardCamera(view)));
  vec3.transformMat3(from, from, towardCamera(to));
  return seenFrom(vec3.add(from, from, round), to);
}

/** A view with another place for its eye. */
function seenFrom(at: vec3, view: View): View {
  const { forward } = axes(view);
  const [x, y, z] = parts(vec3.scaleAndAdd(vec3.create(), at, forward, view.distance));
  return { ...view, x, y, z };
}

/** The view after the mouse has gone `dx`, `dy` pixels while the user looks around: the eye stays, and the view goes with the mouse. */
export function looked(view: View, dx: number, dy: number): View {
  return seenFrom(eye(view), turned(view, dx * 0.003, dy * 0.003));
}

/** How far to go: to the camera's right, the way it looks, and straight up. */
export type Way = { right: number; ahead: number; up: number };

/** The view with the camera moved, its angles kept. */
export function flown(view: View, { right, ahead, up }: Way): View {
  const { forward } = axes(view);
  const { yaw } = view;
  return {
    ...view,
    x: view.x + right * Math.cos(yaw) + ahead * forward[0],
    y: view.y - right * Math.sin(yaw) + ahead * forward[1],
    z: view.z + up + ahead * forward[2],
  };
}

/** The view that looks at a point that is in the middle of it, from where it is. */
export function anchored(view: View, [x, y, z]: readonly [number, number, number]): View {
  return { ...view, x, y, z, distance: vec3.distance(eye(view), [x, y, z]) };
}

/** Blender's numpad step: 15 degrees an orbit. */
const step = (15 * Math.PI) / 180;

/**
 * The view after a numpad key (`event.code`), as Blender's: 1, 3 and 7 look from the front (north), the right and the
 * top, with Ctrl from the opposite side; 4, 6, 8 and 2 take the camera left, right, up and down round what it looks at by 15
 * degrees, with Ctrl pan; 9 turns to the other side; + and - zoom, but not with Ctrl. Null for any other key.
 */
export function numpadView(view: View, code: string, ctrl: boolean): View | null {
  const pan = view.distance * 0.1;
  switch (code) {
    case "Numpad1":
      return { ...upright(view), yaw: ctrl ? Math.PI : 0, pitch: 0 };
    case "Numpad3":
      return { ...upright(view), yaw: ctrl ? Math.PI / 2 : -Math.PI / 2, pitch: 0 };
    case "Numpad7":
      return { ...upright(view), pitch: ctrl ? -steepest : Math.PI / 2 };
    case "Numpad4":
      return ctrl ? panned(view, -pan, 0) : turned(view, step, 0);
    case "Numpad6":
      return ctrl ? panned(view, pan, 0) : turned(view, -step, 0);
    case "Numpad8":
      return ctrl ? panned(view, 0, pan) : turned(view, 0, step);
    case "Numpad2":
      return ctrl ? panned(view, 0, -pan) : turned(view, 0, -step);
    case "Numpad9":
      return { ...upright(view), yaw: view.yaw + Math.PI };
    case "NumpadAdd":
      return ctrl ? null : zoomed(view, 1);
    case "NumpadSubtract":
      return ctrl ? null : zoomed(view, -1);
    default:
      return null;
  }
}

/**
 * The points of the ground at the corners of a view of `width` by `height` pixels, from the top left round.
 * @param z How high the ground is: that of what it looks at, if that is on the ground.
 */
export function groundSeen(
  view: View,
  width: number,
  height: number,
  z = view.z,
): [number, number][] {
  const { x, y, distance } = view;
  const reach = distance * 4;
  const corners = [
    [0, 0],
    [width, 0],
    [width, height],
    [0, height],
  ] as const;
  return corners.map(([px, py]) => {
    const { origin, direction } = ray(view, width, height, px, py);
    // Where the ray meets the height looked at; a corner above the horizon shows as far as the view reaches.
    const down = direction[2] < -0.05 ? (z - origin[2]) / direction[2] : reach;
    const far = Math.min(down, reach);
    const [atX, atY] = [origin[0] + direction[0] * far, origin[1] + direction[1] * far];
    return Number.isFinite(atX + atY) ? [atX, atY] : [x, y];
  });
}

/** How far outside the map's camera bounds the camera may look: just past the playable area's edge in most maps. */
const outside = 512;

/** The view looking at the nearest point that is in some bounds, or a bit outside them. */
export function keptIn(view: View, { left, bottom, right, top }: MapRect): View {
  const kept = (at: number, least: number, most: number) =>
    Math.min(Math.max(at, least - outside), most + outside);
  return { ...view, x: kept(view.x, left, right), y: kept(view.y, bottom, top) };
}

/** The same for the camera itself while it flies: more, as it looks at the edge of the map from outside. */
const flightRoom = 2048;

/**
 * The view with its eye no further outside some bounds than it may fly, or than it was before.
 * @param before The view it came from.
 */
export function eyeKeptIn(view: View, before: View, { left, bottom, right, top }: MapRect): View {
  const [at, was] = [parts(eye(view)), parts(eye(before))];
  const kept = (at: number, was: number, least: number, most: number) =>
    Math.min(Math.max(at, Math.min(least - flightRoom, was)), Math.max(most + flightRoom, was));
  const [x, y] = [kept(at[0], was[0], left, right), kept(at[1], was[1], bottom, top)];
  return { ...view, x: view.x + x - at[0], y: view.y + y - at[1] };
}

/** The furthest that a rectangle is looked at from: the largest map in a view half as wide as high. */
const furthestFramed = 150_000;

/**
 * The view looking at the middle of a rectangle from far enough to see all of it, its angles kept (Blender's Home).
 * @param aspect How many times as wide as high the view is.
 */
export function framed(view: View, { left, bottom, right, top }: MapRect, aspect: number): View {
  const { forward, up } = axes(view);
  const side = vec3.cross(vec3.create(), forward, up);
  const high = Math.tan(fieldOfView / 2);
  const [across, along] = [(right - left) / 2, (top - bottom) / 2];
  const corners = [
    [-across, -along],
    [across, -along],
    [across, along],
    [-across, along],
  ] as const;
  const needed = corners.map(([x, y]) => {
    const corner = vec3.fromValues(x, y, 0);
    const [aside, above] = [vec3.dot(corner, side), vec3.dot(corner, up)].map(Math.abs) as [
      number,
      number,
    ];
    // One on the near side needs more: it is that much closer to the camera than the middle.
    return Math.max(aside / (high * aspect), above / high) - vec3.dot(corner, forward);
  });
  return {
    ...view,
    x: (left + right) / 2,
    y: (bottom + top) / 2,
    distance: Math.min(Math.max(...needed) * 1.1, furthestFramed),
  };
}

/** How many pixels high one of the map's units is where the camera looks, on a canvas so many pixels high. */
export function pixelsPerUnit({ distance }: View, height: number): number {
  return height / 2 / Math.tan(onMap.fieldOfView / 2) / distance;
}
