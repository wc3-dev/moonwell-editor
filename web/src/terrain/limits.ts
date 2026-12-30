/**
 * What its type keeps a thing to, as the core has it (ThingTypes.cs): which way it faces, where on the grid it stands, how large it
 * is, and how it stands on the water and on a slope. So the page shows how a thing will stand before the core has put it there.
 */
import {
  type Footing,
  type MapRect,
  type PlacedThing,
  pathingRules,
  thingRules,
} from "../bridge/index.ts";
import type { MapView } from "../mapView/index.ts";

const { grid } = thingRules;
const { notFloatable, notWalkable } = pathingRules;

/** A quarter turn, in radians. */
export const quarter = Math.PI / 2;

/** How many cells a pathing texture has along x and along y; none of a thing that stands anywhere. */
export type Cells = readonly [across: number, up: number];

/**
 * How many quarters from east a facing in radians counts as, from 0 to 3, for what turns by whole quarters only: the nearest, and
 * halfway between two the next one counter-clockwise (PictureLie.cs).
 */
export function quartersOf(facing: number): number {
  const quarters = Math.floor(Math.round((facing / quarter) * 1000) / 1000 + 0.5) % 4;
  return quarters < 0 ? quarters + 4 : quarters + 0;
}

/** How a pathing texture lies for a facing in radians: turned a quarter at 0 and 180 degrees. */
export const lying = ([across, up]: Cells, facing: number): Cells =>
  quartersOf(facing) % 2 === 0 ? [up, across] : [across, up];

/** The cells that a thing keeps to the grid by, as they lie. A building's lie one way however it faces. */
export function cellsOf({ kind, facing, limits }: PlacedThing): Cells {
  if (!limits) return [0, 0];
  const cells = [limits.cellsX, limits.cellsY] as const;
  return isDoodad({ kind }) ? lying(cells, facing) : cells;
}

/** Whether a thing is one that can be sized, tilted and lifted. */
export const isDoodad = ({ kind }: Pick<PlacedThing, "kind">): boolean =>
  kind === "doodad" || kind === "destructable";

/** Whether a thing keeps to the grid. */
export const keepsToGrid = ({ limits }: PlacedThing): boolean =>
  limits !== null && limits.cellsX > 0 && limits.cellsY > 0;

/**
 * Where a thing stands when it is put at a point: with a pathing texture on the lines of the grid, or between them along an axis
 * with an odd number of its squares.
 * @param cells How many cells it has as they lie.
 * @param down Whether it goes to the lesser of two places in the middle between them, and not to the greater one.
 */
export function snapped(
  [x, y]: readonly [number, number],
  [across, up]: Cells,
  down = false,
): [number, number] {
  if (across === 0 || up === 0) return [x, y];
  const near = (at: number, cells: number) => {
    const off = Math.floor(cells / 2) % 2 === 1 ? grid / 2 : 0;
    // What was turned to the middle between two places can be beside it by the digits that it has.
    const places = (Math.round(at * 10) / 10 - off) / grid;
    return (down ? Math.ceil(places - 0.5) : Math.floor(places + 0.5)) * grid + off;
  };
  return [near(x, across), near(y, up)];
}

/** Whether a point is on the map: the core places nothing off it. */
export const isOn = (
  { left, bottom, right, top }: MapRect,
  { x, y }: { x: number; y: number },
): boolean => x >= left && x <= right && y >= bottom && y <= top;

/** Whether a thing stands one way whatever turns it there: a building, an item or a start location. */
export const staysUnturned = (thing: PlacedThing): boolean =>
  thing.limits?.turns === "never" && !isDoodad(thing);

/** Which way a thing faces that is asked to face a way, in radians. */
export function faced({ facing, limits }: PlacedThing, asked: number): number {
  if (limits?.turns === "never") return facing;
  return limits?.turns === "quarters" ? quartersOf(asked) * quarter : asked;
}

/** What the core makes of a scale: that within the type's least and most, times the type's own. */
function scalesOf({ limits }: PlacedThing) {
  const { least, most, own } = limits?.scales ?? { least: -Infinity, most: Infinity, own: 1 };
  return { own, within: (scale: number) => Math.max(Math.min(scale, most), least) };
}

/** How large a thing is drawn along an axis that is asked to have a scale there. */
export function sized(thing: PlacedThing, asked: number): number {
  const { own, within } = scalesOf(thing);
  return within(Math.max(thingRules.leastScale, Math.min(asked, thingRules.mostScale))) * own;
}

/**
 * How large a thing is drawn along an axis once it is so many times as large. One that another program has made larger or smaller
 * than the editor would grows or shrinks no further, and one that is mirrored stays so.
 */
export function resized(thing: PlacedThing, drawn: number, times: number): number {
  if (times === 1) return drawn;
  const { own, within } = scalesOf(thing);
  const size = Math.abs(drawn / own);
  const smallest = Math.min(within(thingRules.leastScale), size);
  const largest = Math.max(within(thingRules.mostScale), size);
  return Math.sign(drawn) * Math.max(smallest, Math.min(size * times, largest)) * own;
}

/** What things stand on: the ground, the water over it, and what goes there. */
export type Land = Pick<MapView, "groundAt" | "waterAt" | "pathingAt">;

/** Whether ships float at a point and nothing walks, as the core has it (Pathing.cs); nowhere while the pathing is not there. */
const isOnlyForShips = (land: Land, x: number, y: number): boolean =>
  ((land.pathingAt(x, y) ?? 0) & (notWalkable | notFloatable)) === notWalkable;

/** How high what a thing stands on is at a point, and whether that is the water. */
function footAt(land: Land, { limits }: PlacedThing, x: number, y: number) {
  const { floats = "never", footing = null } = limits ?? {};
  const isWet = floats === "always" || (floats === "whereShipsGo" && isOnlyForShips(land, x, y));
  const water = isWet ? land.waterAt(x, y) : null;
  if (water !== null) return { z: water, wet: true };
  const middle = land.groundAt(x, y);
  if (!footing?.highest) return { z: middle, wet: false };
  const { reach } = footing;
  const around = [
    land.groundAt(x + reach, y),
    land.groundAt(x - reach, y),
    land.groundAt(x, y + reach),
    land.groundAt(x, y - reach),
  ];
  return { z: Math.max(middle, ...around), wet: false };
}

/** How high a thing is over what it stands on, as a flyer is, or a doodad whose height is fixed. */
export const overOf = (land: Land, thing: PlacedThing): number =>
  thing.z - footAt(land, thing, thing.x, thing.y).z;

/**
 * A thing as it stands at a point, so high over the ground or the water there. A unit leans with the ground as far as its type lets
 * it, and a building stands on the highest of the ground around its middle (PlacedUnits.cs).
 */
export function stoodAt(
  land: Land,
  thing: PlacedThing,
  [x, y]: readonly [number, number],
  over: number,
): PlacedThing {
  const { z, wet } = footAt(land, thing, x, y);
  const stood = { ...thing, x, y, z: z + over };
  if (thing.kind !== "unit") return stood;
  const footing = wet ? null : thing.limits?.footing;
  return { ...stood, ...(footing ? leanOf(land, footing, stood) : { pitch: 0, roll: 0 }) };
}

/** How far a unit leans with the ground around it. */
function leanOf(
  land: Land,
  { reach, mostPitch, mostRoll }: Footing,
  { x, y, facing }: PlacedThing,
) {
  const far = Math.max(reach, 1);
  const [sin, cos] = [Math.sin(facing), Math.cos(facing)];
  const climb = (east: number, north: number) =>
    (land.groundAt(x + east * far, y + north * far) -
      land.groundAt(x - east * far, y - north * far)) /
    (2 * far);
  const within = (angle: number, most: number) => Math.max(-most, Math.min(angle, most));
  const pitch = within(-Math.atan(climb(cos, sin)), mostPitch);
  return { pitch, roll: within(Math.atan(climb(-sin, cos) * Math.cos(pitch)), mostRoll) };
}
