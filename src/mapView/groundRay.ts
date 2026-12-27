/** Where a ray from the camera meets the ground: the point a click on the map picks. */
import { edgesOf, groundAt, type Terrain } from "./terrain.ts";

/** How far a ray is followed that stays over the map, as one straight down does: further than the camera sees. */
const reach = 200_000;
/** The step it is followed in before the meeting point is narrowed down. */
const step = 16;

/**
 * The first point where the ray from `origin` along `direction` (of length 1) goes below the ground inside the map,
 * found to within a hundredth; null when it meets none.
 */
export function groundPoint(
  terrain: Terrain,
  origin: ArrayLike<number>,
  direction: ArrayLike<number>,
): [number, number, number] | null {
  const { left, bottom, right, top } = edgesOf(terrain);
  const at = (t: number): [number, number, number] => [
    (origin[0] ?? 0) + t * (direction[0] ?? 0),
    (origin[1] ?? 0) + t * (direction[1] ?? 0),
    (origin[2] ?? 0) + t * (direction[2] ?? 0),
  ];
  const below = (point: [number, number, number]) =>
    point[2] <= groundAt(terrain, point[0], point[1]);

  // Where it is over the map.
  const across = between(origin[0] ?? 0, direction[0] ?? 0, left, right);
  const along = between(origin[1] ?? 0, direction[1] ?? 0, bottom, top);
  const from = Math.max(0, across[0], along[0]);
  const to = Math.min(reach, across[1], along[1]);

  let before = from;
  for (let t = from; t <= to; t = t < to ? Math.min(t + step, to) : Number.POSITIVE_INFINITY) {
    if (below(at(t))) {
      // Narrow it down between the last step above the ground and this one.
      let low = before;
      let high = t;
      for (let i = 0; i < 12; i++) {
        const middle = (low + high) / 2;
        if (below(at(middle))) high = middle;
        else low = middle;
      }
      return at(high);
    }
    before = t;
  }
  return null;
}

/** From how far to how far along a line it is between two edges; it ends before it starts where it never is. */
function between(from: number, way: number, low: number, high: number): [number, number] {
  if (way === 0) {
    return from >= low && from <= high
      ? [Number.NEGATIVE_INFINITY, Number.POSITIVE_INFINITY]
      : [Number.POSITIVE_INFINITY, Number.NEGATIVE_INFINITY];
  }
  const [one, other] = [(low - from) / way, (high - from) / way];
  return one < other ? [one, other] : [other, one];
}
