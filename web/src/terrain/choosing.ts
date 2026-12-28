/** Choosing on the map: the things in a box on the screen, a piece of the ground, and what stands on it. */
import {
  type CornerArea,
  groundRules,
  type MapRect,
  type PlacedThing,
  type RegionMark,
  type Scene,
} from "../bridge/index.ts";
import type { Outline } from "../mapView/index.ts";
import { rectangle } from "./groundTools.ts";

/** A box on the view, in the page's pixels from its top left. */
export type Box = { left: number; top: number; width: number; height: number };

/** Where the corners of a map are. */
export type Corners = Pick<Scene, "left" | "bottom" | "columns" | "rows">;

const { tileSize } = groundRules;

/** The box between two points. */
export function boxOf([x0, y0]: [number, number], [x1, y1]: [number, number]): Box {
  return {
    left: Math.min(x0, x1),
    top: Math.min(y0, y1),
    width: Math.abs(x1 - x0),
    height: Math.abs(y1 - y0),
  };
}

/**
 * The numbers of the things whose feet are in a box.
 * @param shows Whether a thing shows: another is not found.
 * @param onView Where a point of the map is on the view; null behind the camera.
 */
export function thingsInBox(
  things: Iterable<PlacedThing>,
  { left, top, width, height }: Box,
  shows: (thing: PlacedThing) => boolean,
  onView: (x: number, y: number, z: number) => [number, number] | null,
): number[] {
  return [...things]
    .filter((thing) => {
      const at = shows(thing) ? onView(thing.x, thing.y, thing.z) : null;
      if (!at) return false;
      const [across, down] = [at[0] - left, at[1] - top];
      return across >= 0 && across <= width && down >= 0 && down <= height;
    })
    .map(({ number }) => number);
}

/** How long the pieces are that a region's edge is looked at in, which goes up and down with the ground, and how many there are at most. */
const edgePiece = { least: tileSize, most: 64 };

/**
 * The numbers of the regions whose edges a box touches or holds. One drawn wholly inside a region is for what lies in there.
 * @param onView Where a point of the ground is on the view; null behind the camera.
 */
export function regionsInBox(
  regions: readonly RegionMark[],
  box: Box,
  onView: (x: number, y: number) => [number, number] | null,
): number[] {
  const touches = ({ left, bottom, right, top }: RegionMark): boolean => {
    const corners = rectangle([left, bottom, right, top]);
    return corners.some(([fromX, fromY], index) => {
      const [toX, toY] = corners[(index + 1) % corners.length] ?? [fromX, fromY];
      const length = Math.hypot(toX - fromX, toY - fromY);
      const pieces = Math.min(Math.ceil(length / edgePiece.least), edgePiece.most) || 1;
      const ends = Array.from({ length: pieces + 1 }, (_, at) =>
        onView(fromX + ((toX - fromX) * at) / pieces, fromY + ((toY - fromY) * at) / pieces),
      );
      return ends.some((end, at) => {
        const before = ends[at - 1];
        return !!end && !!before && crosses(before, end, box);
      });
    });
  };
  return regions.filter(touches).map(({ number }) => number);
}

/** Whether some of a line lies in a box: what is left of it once each side of the box has cut it off. */
function crosses(
  from: readonly [number, number],
  to: readonly [number, number],
  { left, top, width, height }: Box,
): boolean {
  let [first, last] = [0, 1];
  for (const [start, end, least, most] of [
    [from[0], to[0], left, left + width],
    [from[1], to[1], top, top + height],
  ] as const) {
    const along = end - start;
    if (along === 0) {
      if (start < least || start > most) return false;
      continue;
    }
    const [one, other] = [(least - start) / along, (most - start) / along];
    first = Math.max(first, Math.min(one, other));
    last = Math.min(last, Math.max(one, other));
  }
  return first <= last;
}

/** The rectangle between two corners across from each other, whichever of them is the first. */
export const rectBetween = (x0: number, y0: number, x1: number, y1: number): MapRect => ({
  left: Math.min(x0, x1),
  bottom: Math.min(y0, y1),
  right: Math.max(x0, x1),
  top: Math.max(y0, y1),
});

/** The corners between two points of the map, both ends in it, kept to the map. */
export function areaOf(
  { left, bottom, columns, rows }: Corners,
  from: readonly [number, number],
  to: readonly [number, number],
): CornerArea {
  const near = (value: number, start: number, count: number) =>
    Math.min(Math.max(Math.round((value - start) / tileSize), 0), count - 1);
  const [x0, x1] = [near(from[0], left, columns), near(to[0], left, columns)];
  const [y0, y1] = [near(from[1], bottom, rows), near(to[1], bottom, rows)];
  return rectBetween(x0, y0, x1, y1);
}

type Sides = [left: number, bottom: number, right: number, top: number];

/** The sides of so many columns and rows of corners around a point, half a tile outside the outermost. */
export function sidesOf([x, y]: readonly [number, number], columns: number, rows: number): Sides {
  const [across, up] = [(columns * tileSize) / 2, (rows * tileSize) / 2];
  return [x - across, y - up, x + across, y + up];
}

function sidesOfArea({ left, bottom }: Corners, area: CornerArea): Sides {
  const middle = [
    left + ((area.left + area.right) / 2) * tileSize,
    bottom + ((area.bottom + area.top) / 2) * tileSize,
  ] as const;
  return sidesOf(middle, area.right - area.left + 1, area.top - area.bottom + 1);
}

export function areaOutline(corners: Corners, area: CornerArea): Outline {
  return rectangle(sidesOfArea(corners, area));
}

/** The rectangle of an area, from its outermost corners. */
export const areaRect = ({ left, bottom }: Corners, area: CornerArea): MapRect => ({
  left: left + area.left * tileSize,
  bottom: bottom + area.bottom * tileSize,
  right: left + area.right * tileSize,
  top: bottom + area.top * tileSize,
});

/** The same piece of the ground once the map has other corners, as far as it is still there; null when none of it is. */
export function areaAfter(area: CornerArea, before: Corners, now: Corners): CornerArea | null {
  const [across, up] = [
    Math.round((before.left - now.left) / tileSize),
    Math.round((before.bottom - now.bottom) / tileSize),
  ];
  const [left, right] = [
    Math.max(area.left + across, 0),
    Math.min(area.right + across, now.columns - 1),
  ];
  const [bottom, top] = [Math.max(area.bottom + up, 0), Math.min(area.top + up, now.rows - 1)];
  const same =
    left === area.left && right === area.right && bottom === area.bottom && top === area.top;
  if (same) return area;
  return left > right || bottom > top ? null : { left, bottom, right, top };
}

/** The numbers of the things that stand on an area. */
export function thingsOn(
  things: Iterable<PlacedThing>,
  corners: Corners,
  area: CornerArea,
): number[] {
  const [left, bottom, right, top] = sidesOfArea(corners, area);
  return [...things]
    .filter(({ x, y }) => x >= left && x <= right && y >= bottom && y <= top)
    .map(({ number }) => number);
}

/** What a value of some things is, when all have the same; null when they differ, and for none. */
export function common(
  things: readonly PlacedThing[],
  value: (thing: PlacedThing) => number,
): number | null {
  const [first, ...rest] = things.map(value);
  if (first === undefined) return null;
  return rest.every((each) => Math.abs(each - first) < 1e-4) ? first : null;
}

/** The numbers with some more, or without them when all of them are in it already. */
export function toggled(numbers: readonly number[], more: readonly number[]): number[] {
  const kept = new Set(numbers);
  const all = more.every((number) => kept.has(number));
  for (const number of more) {
    if (all) kept.delete(number);
    else kept.add(number);
  }
  return [...kept];
}
