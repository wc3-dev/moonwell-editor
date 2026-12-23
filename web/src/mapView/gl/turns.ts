/**
 * The order in which the parts of a model that blend are drawn, as the game has it (seen in 3.0.1 in Classic, on ghosts,
 * portals and wings): by their priority planes, the lower first, then the farthest from the eye first. Whatever the pose, a
 * geoset counts as where the middle of the extents its file gives it is, an emitter as where its pivot is.
 */
import { instanceFloats } from "./batches.ts";

type Point = ArrayLike<number>;

/** What says when a part's turn comes: its middle is in its model's own space, and what is `last` comes after all the rest. */
export type Turn = { priority: number; middle: Point; last?: boolean };

// How far, squared, a point of a copy's own space is from the eye.
function farness(copy: Point, point: Point, eye: Point): number {
  let sum = 0;
  for (let axis = 0; axis < 3; axis++) {
    let at = copy[12 + axis] ?? 0;
    for (let part = 0; part < 3; part++) at += (copy[part * 4 + axis] ?? 0) * (point[part] ?? 0);
    sum += (at - (eye[axis] ?? 0)) ** 2;
  }
  return sum;
}

/** The parts of a copy of a model, by its matrix, in the order they are drawn. */
export function inTurn<T extends Turn>(parts: readonly T[], copy: Point, eye: Point): readonly T[] {
  if (parts.length < 2) return parts;
  return parts
    .map((part) => ({
      part,
      last: Number(part.last ?? false),
      far: farness(copy, part.middle, eye),
    }))
    .sort((a, b) => a.last - b.last || a.part.priority - b.part.priority || b.far - a.far)
    .map(({ part }) => part);
}

/** The copy nearest the eye of those of `instances` that `kept` names, its first `count`, whose order all of them are drawn in. */
export function nearest(
  instances: Float32Array,
  kept: Uint32Array,
  count: number,
  eye: Point,
): Float32Array {
  let best = 0;
  let least = Number.POSITIVE_INFINITY;
  for (let place = 0; place < count; place++) {
    const copy = kept[place] ?? 0;
    const at = copy * instanceFloats + 12;
    let far = 0;
    for (let axis = 0; axis < 3; axis++) {
      far += ((instances[at + axis] ?? 0) - (eye[axis] ?? 0)) ** 2;
    }
    if (far < least) {
      least = far;
      best = copy;
    }
  }
  return instances.subarray(best * instanceFloats, (best + 1) * instanceFloats);
}
