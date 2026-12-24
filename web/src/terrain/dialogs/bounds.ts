/** What the dialog of the map's size works out before the core is asked. */
import { groundRules, type Scene, type SetBoundsArgs } from "../../bridge/index.ts";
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

/** How many tiles a map has after an edit, and how many of them are played on. */
export function sizeAfter({ columns, rows }: Pick<Scene, "columns" | "rows">, edit: SetBoundsArgs) {
  const across = columns - 1 + edit.addLeft + edit.addRight;
  const up = rows - 1 + edit.addBottom + edit.addTop;
  return {
    across,
    up,
    playAcross: across - edit.left - edit.right,
    playUp: up - edit.bottom - edit.top,
  };
}
