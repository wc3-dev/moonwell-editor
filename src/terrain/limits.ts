/**
 * What its type keeps a thing to, as the core has it (ThingTypes.cs): which way it faces, where on the grid it stands and how
 * large it is. So the page shows how a thing will stand before the core has put it there.
 */
import { type PlacedThing, thingRules } from "../bridge/index.ts";

const { grid } = thingRules;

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
  return kind === "doodad" || kind === "destructable" ? lying(cells, facing) : cells;
}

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

/** Which way a thing faces that is asked to face a way, in radians. */
export function faced({ facing, limits }: PlacedThing, asked: number): number {
  if (limits?.turns === "never") return facing;
  return limits?.turns === "quarters" ? quartersOf(asked) * quarter : asked;
}

/**
 * How large a thing is drawn along an axis once it is so many times as large. One that another program has made larger or smaller
 * than the editor would grows or shrinks no further, and one that is mirrored stays so.
 */
export function resized({ limits }: PlacedThing, drawn: number, times: number): number {
  if (times === 1) return drawn;
  const { least, most, own } = limits?.scales ?? { least: -Infinity, most: Infinity, own: 1 };
  const within = (scale: number) => Math.max(Math.min(scale, most), least);
  const size = Math.abs(drawn / own);
  const smallest = Math.min(within(thingRules.leastScale), size);
  const largest = Math.max(within(thingRules.mostScale), size);
  return Math.sign(drawn) * Math.max(smallest, Math.min(size * times, largest)) * own;
}
