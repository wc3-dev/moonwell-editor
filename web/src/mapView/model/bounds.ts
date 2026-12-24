/** Where a model is and how far it reaches, for a camera that is to have all of it in view. */
import type { Animation } from "./animation.ts";
import { blends, teamGlowId } from "./layers.ts";
import type { Extents } from "./mdx.ts";
import type { MapGeoset, MapModel } from "./model.ts";

/** The middle of a model, and how far it reaches from there. */
export type Framing = { middle: [number, number, number]; radius: number };

type Box = { min: ArrayLike<number>; max: ArrayLike<number> };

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
function boxOf({ geosets, animation }: Pick<MapModel, "geosets" | "animation">): Box | null {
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

/**
 * What a camera is to have in view of a model: its body as its animation starts, leaving out glows and what the animation
 * hides, which the boxes its file gives often count; else the first of those boxes that has a size.
 */
export function framingOf(
  model: Pick<MapModel, "geosets" | "animation">,
  given: readonly (Extents | undefined)[],
): Framing {
  const boxes = given.map((each) =>
    each?.MinimumExtent && each.MaximumExtent
      ? { min: each.MinimumExtent, max: each.MaximumExtent }
      : null,
  );
  for (const box of [boxOf(model), ...boxes]) {
    if (!box) continue;
    const { min, max } = box;
    const side = (axis: number) => (max[axis] ?? 0) - (min[axis] ?? 0);
    const mid = (axis: number) => ((max[axis] ?? 0) + (min[axis] ?? 0)) / 2;
    const radius = Math.hypot(side(0), side(1), side(2)) / 2;
    if (radius > 0 && Number.isFinite(radius)) return { middle: [mid(0), mid(1), mid(2)], radius };
  }
  return { middle: [0, 0, 0], radius: 100 };
}
