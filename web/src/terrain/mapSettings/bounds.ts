/** What the setting of the map's size works out before the core is asked. */
import { groundRules, type Scene, type SetBoundsArgs, toolRules } from "../../bridge/index.ts";
import type { Corners } from "../choosing.ts";

const { tileSize } = groundRules;

/** The bounds a map has, as the edit that changes nothing; null when they are not known. */
export function boundsOf(scene: Corners & Pick<Scene, "bounds">): SetBoundsArgs | null {
  const playable = scene.bounds?.playable;
  if (!playable) return null;
  const tiles = (from: number, to: number) => Math.round((to - from) / tileSize);
  return {
    addLeft: 0,
    addBottom: 0,
    addRight: 0,
    addTop: 0,
    left: tiles(scene.left, playable.left),
    bottom: tiles(scene.bottom, playable.bottom),
    right: tiles(playable.right, scene.left + (scene.columns - 1) * tileSize),
    top: tiles(playable.top, scene.bottom + (scene.rows - 1) * tileSize),
  };
}

type Map = Pick<Scene, "columns" | "rows">;

/** How many tiles a map has after an edit, and how many of them are played on. */
export function sizeAfter({ columns, rows }: Map, edit: SetBoundsArgs) {
  const across = columns - 1 + edit.addLeft + edit.addRight;
  const up = rows - 1 + edit.addBottom + edit.addTop;
  return {
    across,
    up,
    playAcross: across - edit.left - edit.right,
    playUp: up - edit.bottom - edit.top,
  };
}

/** An edge or a corner of the map: which side of it to the right (1) or left (-1), and up (1) or down (-1). 0 is neither. */
export type Grip = { readonly x: -1 | 0 | 1; readonly y: -1 | 0 | 1 };

const { leastSize, mostSize, sizeStep } = toolRules;
const within = (value: number, least: number, most: number) =>
  Math.min(Math.max(value, least), most);

/** The nearest number of tiles a map can have across. One that another program gave an odd size can keep it. */
function nearest(tiles: number, now: number): number {
  const step = within(Math.round(tiles / sizeStep) * sizeStep, leastSize, mostSize);
  return Math.abs(now - tiles) <= Math.abs(step - tiles) ? now : step;
}

/**
 * The edit that gives the map another size, from what an edit has made of it so far.
 * @param size The tiles across and up that it should have; the nearest it can have are taken.
 * @param ratio How many times its height its width stays, as near as the steps allow; null for any.
 * @param grip The edge or corner that moves. Where it is on neither side, both sides move as much.
 */
export function resized(
  map: Map,
  from: SetBoundsArgs,
  size: { across: number; up: number },
  ratio: number | null,
  grip: Grip = { x: 0, y: 0 },
): SetBoundsArgs {
  const now = sizeAfter(map, from);
  const wide =
    ratio === null
      ? size.across
      : within(size.across, leastSize * Math.max(ratio, 1), mostSize * Math.min(ratio, 1));
  const across = nearest(wide, map.columns - 1);
  const up = nearest(ratio === null ? size.up : wide / ratio, map.rows - 1);
  const [left, right] = shared(across - now.across, grip.x);
  const [bottom, top] = shared(up - now.up, grip.y);
  return {
    ...from,
    addLeft: from.addLeft + left,
    addRight: from.addRight + right,
    addBottom: from.addBottom + bottom,
    addTop: from.addTop + top,
  };
}

/** How much of what is added goes to the lower side, and how much to the higher. */
function shared(tiles: number, side: Grip["x"]): [number, number] {
  if (side < 0) return [tiles, 0];
  if (side > 0) return [0, tiles];
  const half = Math.trunc(tiles / 2);
  return [half, tiles - half];
}

/** The edit that a drag of an edge or a corner makes, so many tiles to the right and up from where it began. */
export function dragged(
  map: Map,
  from: SetBoundsArgs,
  grip: Grip,
  by: { x: number; y: number },
  ratio: number | null,
): SetBoundsArgs {
  const now = sizeAfter(map, from);
  const size = { across: now.across + grip.x * by.x, up: now.up + grip.y * by.y };
  if (ratio !== null) {
    // A corner follows the pointer along the map's diagonal, and an edge follows it alone.
    const along = size.across * ratio + size.up;
    if (grip.x === 0) size.across = size.up * ratio;
    else if (grip.y !== 0) size.across = (along * ratio) / (ratio * ratio + 1);
  }
  return resized(map, from, size, ratio, grip);
}
