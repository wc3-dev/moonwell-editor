/**
 * Choosing placed things and pieces of terrain on the map: the things in a box drawn on the screen, the corners under a
 * drag, the things that stand on them, and the same things found again after the app's list changed.
 */
import { mat4, vec4 } from "gl-matrix";
import type { CornerArea } from "../bridge.gen.ts";
import { matrices, type View } from "./camera.ts";
import type { PlacedThing, Terrain, ThingKind } from "./scene.ts";

/** A box on the canvas, in its pixels, its corners in any order. */
export type ScreenBox = { x0: number; y0: number; x1: number; y1: number };

/** The numbers of the things of `kinds` whose feet are in a box on a canvas of `width` by `height`. */
export function thingsInBox(
  things: readonly PlacedThing[],
  view: View,
  width: number,
  height: number,
  box: ScreenBox,
  kinds: ReadonlySet<ThingKind>,
): number[] {
  const { view: eye, projection } = matrices(view, width, height);
  const matrix = mat4.multiply(mat4.create(), projection, eye);
  const [left, right] = [Math.min(box.x0, box.x1), Math.max(box.x0, box.x1)];
  const [top, bottom] = [Math.min(box.y0, box.y1), Math.max(box.y0, box.y1)];
  return things
    .filter((thing) => {
      if (!kinds.has(thing.kind)) return false;
      const at = vec4.transformMat4(vec4.create(), [thing.x, thing.y, thing.z, 1], matrix);
      const w = at[3];
      if (w <= 0) return false;
      const px = ((at[0] / w + 1) / 2) * width;
      const py = ((1 - at[1] / w) / 2) * height;
      return px >= left && px <= right && py >= top && py <= bottom;
    })
    .map((thing) => thing.number);
}

/** The corners a drag from one point to another covers, both ends included, kept to the map. */
export function areaOf(
  terrain: Terrain,
  from: readonly [number, number],
  to: readonly [number, number],
): CornerArea {
  const column = (x: number) =>
    Math.min(Math.max(Math.round((x - terrain.left) / 128), 0), terrain.columns - 1);
  const row = (y: number) =>
    Math.min(Math.max(Math.round((y - terrain.bottom) / 128), 0), terrain.rows - 1);
  return {
    left: Math.min(column(from[0]), column(to[0])),
    bottom: Math.min(row(from[1]), row(to[1])),
    right: Math.max(column(from[0]), column(to[0])),
    top: Math.max(row(from[1]), row(to[1])),
  };
}

/** An area's outline on the map, half a tile outside its corners. */
export function areaOutline(terrain: Terrain, area: CornerArea): [number, number][] {
  const x = (column: number) => terrain.left + column * 128;
  const y = (row: number) => terrain.bottom + row * 128;
  const [l, b, r, t] = [
    x(area.left) - 64,
    y(area.bottom) - 64,
    x(area.right) + 64,
    y(area.top) + 64,
  ];
  return [
    [l, b],
    [r, b],
    [r, t],
    [l, t],
  ];
}

/** The numbers of the things standing on an area's corners. */
export function thingsOn(
  things: readonly PlacedThing[],
  terrain: Terrain,
  area: CornerArea,
): number[] {
  const [low, , high] = areaOutline(terrain, area);
  if (!low || !high) return [];
  return things
    .filter(
      (thing) => thing.x >= low[0] && thing.x <= high[0] && thing.y >= low[1] && thing.y <= high[1],
    )
    .map((thing) => thing.number);
}

/**
 * The numbers `was` have in `things`, the app's list read again: a thing is known by the name triggers use for it, or by
 * its type and place without one; or by its number, when the list is as long as `count` was and it has its type there
 * (it moved). One that is gone is left out.
 */
export function foundAgain(
  was: readonly PlacedThing[],
  things: readonly PlacedThing[],
  count = 0,
): number[] {
  const key = (thing: PlacedThing) =>
    thing.ref ?? `${thing.kind} ${thing.typeId} ${thing.owner} ${thing.x} ${thing.y}`;
  const numbers = new Map(things.map((thing) => [key(thing), thing.number]));
  const moved = (thing: PlacedThing) => {
    const same = things.length === count ? things[thing.number - 1] : undefined;
    return same?.kind === thing.kind && same.typeId === thing.typeId ? same.number : undefined;
  };
  return was
    .map((thing) => numbers.get(key(thing)) ?? moved(thing))
    .filter((number) => number !== undefined);
}

/** `numbers` with `more` added, or, when all of `more` are in it already, taken out. */
export function toggled(numbers: readonly number[], more: readonly number[]): number[] {
  const kept = new Set(numbers);
  const all = more.every((number) => kept.has(number));
  for (const number of more) {
    if (all) kept.delete(number);
    else kept.add(number);
  }
  return [...kept];
}
