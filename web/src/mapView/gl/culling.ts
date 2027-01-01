/**
 * Which copies of a model a view can see: each copy's place tested against the view's six planes, the model's reach (times
 * the copy's scale) beyond them still counted in, so a pass draws only what it can show: a map's thousands of HD trees drawn
 * twice a frame, for the screen and the sun, were too slow.
 */
import type { mat4 } from "gl-matrix";
import { rowOf } from "../matrix.ts";
import type { Animation } from "../model/animation.ts";
import { instanceFloats } from "./batches.ts";

/** The square of how long a column of a bone's matrix is, which is three rows of four from `at` on. */
function squared(poses: Float32Array, at: number, column: number): number {
  const [x = 0, y = 0, z = 0] = [
    poses[at + column],
    poses[at + 4 + column],
    poses[at + 8 + column],
  ];
  return x * x + y * y + z * z;
}

/**
 * How far a model reaches from its origin: its farthest vertex, as much farther as a bone makes that in its animation by its
 * size and by moving (a bird circling far from where it stands), a little more.
 */
export function modelReach(
  positions: readonly ArrayLike<number>[],
  { poses, boneTexels }: Pick<Animation, "poses" | "boneTexels">,
): number {
  let reach = 0;
  for (const list of positions) {
    for (let i = 0; i + 2 < list.length; i += 3) {
      reach = Math.max(reach, Math.hypot(list[i] ?? 0, list[i + 1] ?? 0, list[i + 2] ?? 0));
    }
  }
  let most = reach;
  for (let at = 0; at + 11 < poses.length; at += boneTexels * 4) {
    // The first three columns are what the axes become, and the last is how far it moves.
    const [x, y, z] = [squared(poses, at, 0), squared(poses, at, 1), squared(poses, at, 2)];
    const moved = Math.sqrt(squared(poses, at, 3));
    most = Math.max(most, Math.sqrt(Math.max(x, y, z)) * reach + moved);
  }
  return most + 16;
}

/** The ground's greatest height either way: a cliff stands on it, beyond its copy's place. */
export function reliefReach(relief: Float32Array): number {
  let most = 0;
  for (const height of relief) most = Math.max(most, Math.abs(height));
  return most;
}

/** The six planes that bound what a view sees, four numbers each: the normal, of unit length and pointing inward, and how far. */
export function planesOf(m: mat4): Float32Array {
  const last = rowOf(m, 3);
  const sides = new Float32Array(24);
  // Each is the last row with another added or taken away (Gribb and Hartmann).
  for (let side = 0; side < 6; side++) {
    const other = rowOf(m, side >> 1);
    const sign = side % 2 === 0 ? 1 : -1;
    const plane = last.map((value, i) => value + sign * (other[i] ?? 0));
    const length = Math.hypot(plane[0] ?? 0, plane[1] ?? 0, plane[2] ?? 0) || 1;
    sides.set(
      plane.map((value) => value / length),
      side * 4,
    );
  }
  return sides;
}

/**
 * The planes that bound where what casts a shadow on something between the planes of a view stands: those of the view that it may not
 * be behind however near the sun it is, and where the sun is over the edge between one of these and one that it may be behind, the
 * plane that goes from there to the sun.
 * @param toward The way to the sun.
 * @param margin How far beyond what is seen shadows count.
 */
export function castingPlanes(
  view: Float32Array,
  toward: readonly [number, number, number],
  margin: number,
): Float32Array {
  const planes = Array.from({ length: view.length / 4 }, (_, side) => {
    const [a = 0, b = 0, c = 0, d = 0] = view.subarray(side * 4, side * 4 + 4);
    const along = a * toward[0] + b * toward[1] + c * toward[2];
    return { plane: [a, b, c, d + margin], along };
  });
  const closed = planes.filter(({ along }) => along >= 0);
  const open = planes.filter(({ along }) => along < 0);
  // What is before both planes is before every mean of them, and this one goes along the way to the sun.
  const edges = closed.flatMap((one) =>
    open.map((other) => {
      const mean = one.plane.map(
        (part, i) => one.along * (other.plane[i] ?? 0) - other.along * part,
      );
      const length = Math.hypot(mean[0] ?? 0, mean[1] ?? 0, mean[2] ?? 0);
      return length > 1e-6 ? mean.map((part) => part / length) : one.plane;
    }),
  );
  return Float32Array.from([...closed.map(({ plane }) => plane), ...edges].flat());
}

/** How many numbers a ball has. */
export const ballFloats = 4;

/**
 * A ball around each copy of a model that all of it is in: its middle is the copy's place, and its radius how far the model reaches,
 * times the copy's scale.
 * @param emitted How far its particles do, which are no smaller on a smaller copy.
 */
export function ballsOf(
  instances: Float32Array,
  count: number,
  reach: number,
  emitted = 0,
): Float32Array {
  const balls = new Float32Array(count * ballFloats);
  for (let copy = 0; copy < count; copy++) {
    let most = 0;
    for (let axis = 0; axis < 3; axis++) {
      const at = copy * instanceFloats + axis * 4;
      const [x = 0, y = 0, z = 0] = [instances[at], instances[at + 1], instances[at + 2]];
      most = Math.max(most, x * x + y * y + z * z);
    }
    const [scale, place] = [Math.sqrt(most), copy * instanceFloats + 12];
    balls.set(instances.subarray(place, place + 3), copy * ballFloats);
    balls[copy * ballFloats + 3] = Math.max(reach * scale, emitted * Math.max(scale, 1));
  }
  return balls;
}

/** Puts in `kept` which of a model's copies a view with these planes sees, in order, by their balls; gives how many. */
export function seen(balls: Float32Array, sides: Float32Array, kept: Uint32Array): number {
  // A camera that moves has every copy of a map looked through: nothing is made here, and a copy's numbers lie side by side.
  const all = sides.length;
  let count = 0;
  for (let at = 0; at < balls.length; at += ballFloats) {
    const x = balls[at] ?? 0;
    const y = balls[at + 1] ?? 0;
    const z = balls[at + 2] ?? 0;
    const near = -(balls[at + 3] ?? 0);
    let side = 0;
    while (
      side < all &&
      (sides[side] ?? 0) * x +
        (sides[side + 1] ?? 0) * y +
        (sides[side + 2] ?? 0) * z +
        (sides[side + 3] ?? 0) >=
        near
    ) {
      side += 4;
    }
    if (side === all) kept[count++] = at / ballFloats;
  }
  return count;
}
