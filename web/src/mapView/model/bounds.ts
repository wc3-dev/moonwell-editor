/** Where a model is and how far it reaches, for a camera that is to have all of it in view. */
import { type mat4, vec3 } from "gl-matrix";
import type { Animation } from "./animation.ts";
import { blends, teamGlowId } from "./layers.ts";
import type { Extents } from "./mdx.ts";
import type { MapGeoset, MapModel } from "./model.ts";

/** A point of a model. */
export type Point = [x: number, y: number, z: number];

/** The middle of a model, and how far it reaches from there. */
export type Framing = { middle: Point; radius: number };

type Box = { min: ArrayLike<number>; max: ArrayLike<number> };
type Body = Pick<MapModel, "geosets" | "animation">;

/** Whether a geoset is a thing's body, and not the glow or the sheets of an effect around it. */
function isBody({ layers: [first] }: MapGeoset): boolean {
  if (!first || first.texture.name === teamGlowId) return false;
  return [blends.none, blends.key, blends.blend].includes(first.blend);
}

/** Calls `at` with where each vertex of a geoset is in the first frame of its model's animation. */
function eachPlace(
  { positions, bones, weights }: MapGeoset,
  { poses, boneTexels, bones: sets }: Animation,
  at: (x: number, y: number, z: number) => void,
): void {
  for (let vertex = 0; vertex * 3 < positions.length; vertex++) {
    const [x = 0, y = 0, z = 0] = positions.subarray(vertex * 3, vertex * 3 + 3);
    const place = [0, 0, 0];
    let total = 0;
    for (let i = vertex * 4; sets > 0 && i < vertex * 4 + 4; i++) {
      const weight = weights[i] ?? 0;
      if (weight === 0) continue;
      total += weight;
      const row = (bones[i] ?? 0) * boneTexels * 4;
      for (let axis = 0; axis < 3; axis++) {
        const [a = 0, b = 0, c = 0, d = 0] = poses.subarray(row + axis * 4, row + axis * 4 + 4);
        place[axis] = (place[axis] ?? 0) + weight * (a * x + b * y + c * z + d);
      }
    }
    if (total === 0) at(x, y, z);
    else at((place[0] ?? 0) / total, (place[1] ?? 0) / total, (place[2] ?? 0) / total);
  }
}

/** The box around a model's body as its animation starts; null for a model without one. */
function boxOf({ geosets, animation }: Body): Box | null {
  const min = [Infinity, Infinity, Infinity];
  const max = [-Infinity, -Infinity, -Infinity];
  for (const geoset of geosets.filter(isBody)) {
    eachPlace(geoset, animation, (...place) => {
      place.forEach((part, axis) => {
        min[axis] = Math.min(min[axis] ?? part, part);
        max[axis] = Math.max(max[axis] ?? part, part);
      });
    });
  }
  return min.every(Number.isFinite) ? { min, max } : null;
}

function middleOf({ min, max }: Box): Point {
  const middle = (axis: number) => ((max[axis] ?? 0) + (min[axis] ?? 0)) / 2;
  return [middle(0), middle(1), middle(2)];
}

/**
 * How far a model reaches over the ground from its place, as its animation starts: Reforged's store many bodies much smaller than
 * they stand, and their bones make them larger. Its effects count only where it has no body.
 * @param link Where it stands in the model that brings it along, whose place it is then; null for one by itself.
 */
export function groundReach(model: Body, link: mat4 | null = null): number {
  // A link is of one model alone.
  const reach = reaches.get(link ?? model) ?? reachOf(model, link);
  reaches.set(link ?? model, reach);
  return reach;
}

const reaches = new WeakMap<Body | mat4, number>();

function reachOf({ geosets, animation }: Body, link: mat4 | null): number {
  const bodies = geosets.filter(isBody);
  const place = vec3.create();
  let reach = 0;
  for (const geoset of bodies.length > 0 ? bodies : geosets) {
    eachPlace(geoset, animation, (...at) => {
      vec3.set(place, ...at);
      if (link) vec3.transformMat4(place, place, link);
      reach = Math.max(reach, Math.hypot(place[0], place[1]));
    });
  }
  return reach;
}

const middles = new WeakMap<Body, Point | null>();

/**
 * The middle of a model's body as its animation starts, by the mass of what is seen: each triangle counts by its size. So a long
 * weapon, a banner or a horn hardly moves it, as it does the middle of the box around them (mdlsvensson, 2026-12-25). Null for a
 * model without a body.
 * @param link Where it stands in the model that brings it along, whose own space the middle is in then.
 */
export function bodyMiddle(model: Body, link: mat4 | null = null): Point | null {
  let middle = middles.get(model);
  if (middle === undefined) {
    middle = massMiddle(model);
    middles.set(model, middle);
  }
  if (!middle || !link) return middle;
  const [x = 0, y = 0, z = 0] = vec3.transformMat4(vec3.create(), middle, link);
  return [x, y, z];
}

function massMiddle({ geosets, animation }: Body): Point | null {
  const sum: Point = [0, 0, 0];
  let mass = 0;
  for (const geoset of geosets.filter(isBody)) {
    const places: Point[] = [];
    eachPlace(geoset, animation, (...place) => places.push(place));
    const { indices } = geoset;
    for (let at = 0; at + 2 < indices.length; at += 3) {
      const [a, b, c] = [0, 1, 2].map((corner) => places[indices[at + corner] ?? 0]);
      if (!a || !b || !c) continue;
      const size = vec3.length(
        vec3.cross(vec3.create(), vec3.sub(vec3.create(), b, a), vec3.sub(vec3.create(), c, a)),
      );
      if (!Number.isFinite(size)) continue;
      mass += size;
      for (const axis of [0, 1, 2] as const)
        sum[axis] += (size * (a[axis] + b[axis] + c[axis])) / 3;
    }
  }
  return mass > 0 ? [sum[0] / mass, sum[1] / mass, sum[2] / mass] : null;
}

/**
 * What a camera is to have in view of a model: its body as its animation starts, leaving out glows and what the animation
 * hides, which the boxes its file gives often count; else the first of those boxes that has a size.
 */
export function framingOf(model: Body, given: readonly (Extents | undefined)[]): Framing {
  const boxes = given.map((each) =>
    each?.MinimumExtent && each.MaximumExtent
      ? { min: each.MinimumExtent, max: each.MaximumExtent }
      : null,
  );
  for (const box of [boxOf(model), ...boxes]) {
    if (!box) continue;
    const { min, max } = box;
    const side = (axis: number) => (max[axis] ?? 0) - (min[axis] ?? 0);
    const radius = Math.hypot(side(0), side(1), side(2)) / 2;
    if (radius > 0 && Number.isFinite(radius)) return { middle: middleOf(box), radius };
  }
  return { middle: [0, 0, 0], radius: 100 };
}
