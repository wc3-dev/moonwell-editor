import { type PlacedThing, playerRules } from "../bridge/index.ts";
import { type MapPick, t } from "../controls/index.ts";
import type { Mark, Under } from "../mapView/index.ts";
import type { DrawnMap } from "./drawnMap.svelte.ts";

/** The one thing meant at a point of the map. */
export type Found = { what: "thing"; number: number } | { what: "mark"; mark: Mark } | Ground;
type Ground = { what: "ground"; x: number; y: number; z: number };

/**
 * What is meant where the mouse is: a placed thing, else a camera, a region, or the ground; null off the map.
 * @param wanted The only things that count, when the user is to point at one.
 */
export function foundAt(
  under: Under | null,
  wanted: MapPick | readonly MapPick[] | null = null,
): Found | null {
  if (!under) return null;
  const { thing, camera, region, ground } = under;
  const only: readonly string[] | null = typeof wanted === "string" ? [wanted] : wanted;
  const counts = (what: string) => only === null || only.includes(what);
  if (thing && counts(thing.kind)) {
    return { what: "thing", number: thing.number };
  }
  if (camera && counts("camera")) {
    return { what: "mark", mark: { kind: "camera", number: camera.number } };
  }
  if (region && counts("region")) {
    return { what: "mark", mark: { kind: "region", number: region.number } };
  }
  if (!ground || !counts("point")) return null;
  const [x, y, z] = ground;
  return { what: "ground", x, y, z };
}

/** What there is to say of something on the map. */
export type Described = {
  text: string;
  /** Who owns it, for a unit or a start location; "" for the rest. */
  owner: string;
  x: number;
  y: number;
};

/** Something found, as the map has it now; null when it is gone. */
export function describe(found: Found, { scene, things }: Pick<DrawnMap, "scene" | "things">) {
  if (found.what === "thing") {
    const thing = things.get(found.number);
    return thing ? describeThing(thing) : null;
  }
  if (found.what === "ground") {
    const { x, y, z } = found;
    const at = { x: Math.round(x), y: Math.round(y), z: Math.round(z) };
    return { text: t("terrain.point", at), owner: "", x, y };
  }
  const { kind, number } = found.mark;
  if (kind === "camera") {
    const camera = scene?.cameras.find((each) => each.number === number);
    return camera
      ? { text: words(camera.name, camera.ref), owner: "", x: camera.x, y: camera.y }
      : null;
  }
  const region = scene?.regions.find((each) => each.number === number);
  if (!region) return null;
  const { left, right, bottom, top, name, ref } = region;
  return { text: words(name, ref), owner: "", x: (left + right) / 2, y: (bottom + top) / 2 };
}

export function describeThing(thing: PlacedThing): Described {
  const { name, typeId, ref, x, y } = thing;
  return { text: words(name, typeId, ref), owner: ownerOf(thing), x, y };
}

function words(...parts: (string | null)[]): string {
  return parts.filter(Boolean).join(" · ");
}

function ownerOf({ kind, owner }: PlacedThing): string {
  if ((kind !== "unit" && kind !== "startLocation") || owner < 0) return "";
  return playerName(owner);
}

/** What a player is called by their number alone, for one that the map does not have too. */
export function playerName(number: number): string {
  if (number === playerRules.neutralHostile) return t("player.hostile");
  if (number === playerRules.neutralPassive) return t("player.passive");
  return t("player.number", { number: number + 1 });
}
