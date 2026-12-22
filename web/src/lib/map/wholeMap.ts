/** What the whole-map dialogs work out before the app is asked: a map's new size, and a tileset's edit. */
import type { BoundsEdit, CliffChoice, TilesetEdit, TilesetView } from "../bridge.gen.ts";

/** How large a map of `columns` by `rows` tiles is after an edit, and how much of it is played on. */
export function sizedMap(
  columns: number,
  rows: number,
  edit: BoundsEdit,
): { columns: number; rows: number; playColumns: number; playRows: number } {
  const [across, up] = [
    columns + edit.addLeft + edit.addRight,
    rows + edit.addBottom + edit.addTop,
  ];
  return {
    columns: across,
    rows: up,
    playColumns: across - edit.left - edit.right,
    playRows: up - edit.bottom - edit.top,
  };
}

/** The tileset edit that changes nothing. */
export function editOf(view: TilesetView): TilesetEdit {
  return {
    tileset: view.tileset,
    tiles: view.tiles.map((each) => each.id),
    cliffs: view.cliffs.map((each) => each.id),
    replaceTiles: {},
    replaceCliffs: {},
  };
}

/** `ids` with the one at `at` moved by `by` places. */
export function shifted(ids: readonly string[], at: number, by: number): string[] {
  const to = at + by;
  const id = ids[at];
  if (id === undefined || to < 0 || to >= ids.length) return [...ids];
  const next = ids.filter((_, index) => index !== at);
  next.splice(to, 0, id);
  return next;
}

/** The edit with a tile or cliff type listed too; a cliff type brings the tile its corners show. */
export function listed(edit: TilesetEdit, id: string, cliff: CliffChoice | null): TilesetEdit {
  const add = (ids: readonly string[], more: string) =>
    ids.includes(more) ? [...ids] : [...ids, more];
  return cliff
    ? {
        ...edit,
        cliffs: add(edit.cliffs, id),
        tiles: cliff.groundTile ? add(edit.tiles, cliff.groundTile) : edit.tiles,
      }
    : { ...edit, tiles: add(edit.tiles, id) };
}

/** The edit with a tile or cliff type taken off the list, the corners that hold it getting `by` (the first left). */
export function unlisted(edit: TilesetEdit, id: string, cliffs: boolean, by?: string): TilesetEdit {
  const kept = (cliffs ? edit.cliffs : edit.tiles).filter((each) => each !== id);
  const to = by ?? kept[0];
  const was = cliffs ? edit.replaceCliffs : edit.replaceTiles;
  // What was to become it becomes its replacement.
  const replace = Object.fromEntries(
    Object.entries({ ...was, ...(to ? { [id]: to } : {}) }).map(([from, into]) => [
      from,
      into === id && to ? to : into,
    ]),
  );
  return cliffs
    ? { ...edit, cliffs: kept, replaceCliffs: replace }
    : { ...edit, tiles: kept, replaceTiles: replace };
}
