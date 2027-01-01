/**
 * Finding what is under the mouse. Placed things are drawn a second time into a hidden picture, each in a colour that is
 * its number (0 for nothing), so the colour under the mouse names it whatever its shape; regions are found flat on the map,
 * and cameras by where their crosses are on the view (`MapView.cameraUnder`).
 */
import type { RegionMark } from "../bridge/index.ts";

/** The number a pick pass's colour names; 0 for nothing (the pass clears to no alpha). */
export function colorToNumber(r: number, g: number, b: number, a: number): number {
  return a === 255 ? r | (g << 8) | (b << 16) : 0;
}

/** The smallest region that holds the point, of two as large the last, which is painted over the other; null for none. */
export function regionAt(regions: readonly RegionMark[], x: number, y: number): RegionMark | null {
  let best: RegionMark | null = null;
  let area = Number.POSITIVE_INFINITY;
  for (const region of regions) {
    if (x < region.left || x > region.right || y < region.bottom || y > region.top) continue;
    const size = (region.right - region.left) * (region.top - region.bottom);
    if (size <= area) {
      best = region;
      area = size;
    }
  }
  return best;
}
