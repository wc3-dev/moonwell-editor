/**
 * The fields the user marked as favourites, by the kind of object (mdlsvensson, 2026-11-01). `state.json` keeps them, so they
 * are the same in every map.
 */
import { type Kind, objectRules } from "../bridge/index.ts";
import { remember, remembered } from "../settings/index.ts";

/** The ids of a kind's favourites; none for anything else in the file. */
export function favourites(kind: Kind): string[] {
  const kept = remembered("favourites") as Partial<Record<Kind, unknown>> | null | undefined;
  const ids = kept?.[kind];
  return Array.isArray(ids) ? ids.filter((id) => typeof id === "string") : [];
}

/** Makes a field a favourite, or no longer one. */
export function switchFavourite(kind: Kind, id: string): void {
  const all = objectRules.kinds.map((each): [Kind, string[]] => {
    const ids = favourites(each);
    if (each !== kind) return [each, ids];
    return [each, ids.includes(id) ? ids.filter((other) => other !== id) : [...ids, id]];
  });
  remember("favourites", Object.fromEntries(all.filter(([, ids]) => ids.length > 0)));
}
