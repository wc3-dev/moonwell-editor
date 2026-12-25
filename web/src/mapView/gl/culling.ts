/**
 * Which copies of a model a view can see: each copy's place tested against the view's six planes, the model's reach (times
 * the copy's scale) beyond them still counted in, so a pass draws only what it can show: a map's thousands of HD trees drawn
 * twice a frame, for the screen and the sun, were too slow.
 */
import type { mat4 } from "gl-matrix";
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

/** How far a model reaches over the ground from its origin, standing as its file has it. */
export function groundReach(positions: readonly ArrayLike<number>[]): number {
  let reach = 0;
  for (const list of positions) {
    for (let i = 0; i + 2 < list.length; i += 3) {
      reach = Math.max(reach, Math.hypot(list[i] ?? 0, list[i + 1] ?? 0));
    }
  }
  return reach;
}

/** The ground's greatest height either way: a cliff stands on it, beyond its copy's place. */
export function reliefReach(relief: Float32Array): number {
  let most = 0;
  for (const height of relief) most = Math.max(most, Math.abs(height));
  return most;
}

/** The six planes that bound what a view sees, four numbers each: the normal, of unit length and pointing inward, and how far. */
export function planesOf(m: mat4): Float32Array {
  const row = (r: number) => [m[r] ?? 0, m[4 + r] ?? 0, m[8 + r] ?? 0, m[12 + r] ?? 0];
  const last = row(3);
  const sides = new Float32Array(24);
  // Each is the last row with another added or taken away (Gribb and Hartmann).
  for (let side = 0; side < 6; side++) {
    const other = row(side >> 1);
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

/** How far each copy of a model reaches from its place: as far as the model, times the copy's scale. */
export function radiiOf(instances: Float32Array, count: number, reach: number): Float32Array {
  const radii = new Float32Array(count);
  for (let copy = 0; copy < count; copy++) {
    let most = 0;
    for (let axis = 0; axis < 3; axis++) {
      const at = copy * instanceFloats + axis * 4;
      const [x = 0, y = 0, z = 0] = [instances[at], instances[at + 1], instances[at + 2]];
      most = Math.max(most, x * x + y * y + z * z);
    }
    radii[copy] = reach * Math.sqrt(most);
  }
  return radii;
}

/** Puts in `kept` which of a model's copies, one for each of `radii`, a view with these planes sees, in order; gives how many. */
export function seen(
  instances: Float32Array,
  radii: Float32Array,
  sides: Float32Array,
  kept: Uint32Array,
): number {
  let count = 0;
  for (let copy = 0; copy < radii.length; copy++) {
    const at = copy * instanceFloats + 12;
    const x = instances[at] ?? 0;
    const y = instances[at + 1] ?? 0;
    const z = instances[at + 2] ?? 0;
    const near = -(radii[copy] ?? 0);
    let inside = true;
    for (let side = 0; inside && side < 24; side += 4) {
      const [a = 0, b = 0] = [sides[side], sides[side + 1]];
      inside = a * x + b * y + (sides[side + 2] ?? 0) * z + (sides[side + 3] ?? 0) >= near;
    }
    if (inside) kept[count++] = copy;
  }
  return count;
}
