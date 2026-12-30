/**
 * What a drag does at the map's edge. There is nothing under the mouse past it, and the browser tells of a quick mouse at places
 * far apart, so the last one on the map can be well short of the edge.
 */
import type { MapRect } from "../../bridge/index.ts";
import type { At, MapView } from "../../mapView/index.ts";
import { gripOnLevel } from "../gizmo.ts";
import type { Point } from "./hand.ts";

/**
 * Where the mouse is past the map's edge, as if what shows went on there as high as at the point where it was last; null where it
 * is over the horizon.
 */
export function pastEdge(
  view: Pick<MapView, "ray" | "surfaceAt">,
  [x, y]: Point,
  at: At,
): Point | null {
  const by = gripOnLevel(view.ray(at), [x, y, view.surfaceAt(x, y)]);
  return by && [x + by[0], y + by[1]];
}

/** The point of a map nearest to one that may be off it. */
export const keptOn = ({ left, bottom, right, top }: MapRect, [x, y]: Point): Point => [
  Math.min(Math.max(x, left), right),
  Math.min(Math.max(y, bottom), top),
];

/** The edges that what is moved from a point is kept in: the map's, but out to that point if it is off the map already. */
export const roomFrom = ({ left, bottom, right, top }: MapRect, [x, y]: Point): MapRect => ({
  left: Math.min(left, x),
  bottom: Math.min(bottom, y),
  right: Math.max(right, x),
  top: Math.max(top, y),
});

/** Where the way from a point on a map to one off it goes over the edge. */
export function crossing({ left, bottom, right, top }: MapRect, from: Point, to: Point): Point {
  const share = (start: number, end: number, least: number, most: number) => {
    if (end > most) return (most - start) / (end - start);
    return end < least ? (least - start) / (end - start) : 1;
  };
  const way = Math.min(share(from[0], to[0], left, right), share(from[1], to[1], bottom, top));
  return keptOn({ left, bottom, right, top }, [
    from[0] + (to[0] - from[0]) * way,
    from[1] + (to[1] - from[1]) * way,
  ]);
}
