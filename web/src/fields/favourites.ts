/**
 * The fields the user marked as favourites, by the kind of object or the group of settings (mdlsvensson, 2026-11-01). `state.json` keeps them, so they
 * are the same in every map.
 */
import type { Kind } from "../bridge/index.ts";
import { remembered, rememberInList } from "../settings/index.ts";
import type { Sheet } from "./panel.svelte.ts";

/** The ids of a kind's favourites; none for anything else in the file. */
export function favourites(kind: Kind | Sheet): string[] {
  const kept = remembered("favourites") as
    | Partial<Record<Kind | Sheet, unknown>>
    | null
    | undefined;
  const ids = kept?.[kind];
  return Array.isArray(ids) ? ids.filter((id) => typeof id === "string") : [];
}

/** Makes a field a favourite, or no longer one. */
export function switchFavourite(kind: Kind | Sheet, id: string): void {
  const marked = favourites(kind).includes(id);
  rememberInList(["favourites", kind], marked ? { remove: id } : { add: id });
}
