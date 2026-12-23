import { type PlacedThing, playerRules } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import type { Under } from "../mapView/index.ts";

/** What the mouse is over, or a click chose. */
export type Picked = {
  /** What it is, in words. */
  text: string;
  /** Who owns it, for a unit or a start location; "" for the rest. */
  owner: string;
  x: number;
  y: number;
  /** The placed thing it is; null for the rest. */
  thing: PlacedThing | null;
  /** The trigger name of the region or camera it is; null for the rest. */
  mark: string | null;
};

/** The one thing meant at a point of the map: a placed thing, else a camera, a region, or the ground; null off the map. */
export function picked({ thing, camera, region, ground }: Under): Picked | null {
  if (thing) {
    const { x, y, name, typeId, ref } = thing;
    return { text: words(name, typeId, ref), owner: ownerOf(thing), x, y, thing, mark: null };
  }
  if (camera) {
    const { x, y, name, ref } = camera;
    return { text: words(name, ref), owner: "", x, y, thing, mark: ref };
  }
  if (region) {
    const { left, right, bottom, top, name, ref } = region;
    const [x, y] = [(left + right) / 2, (bottom + top) / 2];
    return { text: words(name, ref), owner: "", x, y, thing, mark: ref };
  }
  if (!ground) return null;
  const [x, y, z] = ground;
  const at = { x: Math.round(x), y: Math.round(y), z: Math.round(z) };
  return { text: t("terrain.point", at), owner: "", x, y, thing, mark: null };
}

function words(...parts: (string | null)[]): string {
  return parts.filter(Boolean).join(" · ");
}

function ownerOf({ kind, owner }: PlacedThing): string {
  if ((kind !== "unit" && kind !== "startLocation") || owner < 0) return "";
  if (owner === playerRules.neutralHostile) return t("player.hostile");
  if (owner === playerRules.neutralPassive) return t("player.passive");
  return t("player.number", { number: owner + 1 });
}
