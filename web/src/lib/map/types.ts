/**
 * The types that can be placed, carried or dropped, as the docks and dialogs offer them: the Object Editor's lists, and
 * the ids that stand for one picked by chance when the game starts, which no list holds.
 */
import type { Kind } from "../api.ts";
import type { PlaceKind, TreeEntry } from "../bridge.gen.ts";
import { type TextKey, t } from "../text.ts";

/** A type to choose. */
export type TypeChoice = { id: string; name: string; icon: string };

/** The Object Editor kind each kind of placed thing has; a start location has none. */
export const objectKind: Record<PlaceKind, Kind | null> = {
  Unit: "unit",
  Item: "item",
  Destructable: "destructable",
  Doodad: "doodad",
  StartLocation: null,
};

/** The item classes in the game's order, each with the letter its random ids have; the last is any of them. */
export const itemClasses: { number: number; letter: string; key: TextKey }[] = [
  { number: 0, letter: "i", key: "terrain.itemClass.permanent" },
  { number: 1, letter: "j", key: "terrain.itemClass.charged" },
  { number: 2, letter: "k", key: "terrain.itemClass.powerUp" },
  { number: 3, letter: "l", key: "terrain.itemClass.artifact" },
  { number: 4, letter: "m", key: "terrain.itemClass.purchasable" },
  { number: 5, letter: "n", key: "terrain.itemClass.campaign" },
  { number: 6, letter: "o", key: "terrain.itemClass.miscellaneous" },
  { number: 8, letter: "Y", key: "terrain.itemClass.any" },
];

/** The most a random item's level is; units go to 10. */
export const mostItemLevel = 8;

/** The things a click can place that stand for one picked by chance. */
export const randomThings: Partial<Record<PlaceKind, TypeChoice[]>> = {
  Unit: [
    { id: "uDNR", name: t("app.terrain.randomUnit"), icon: "" },
    { id: "bDNR", name: t("app.terrain.randomBuilding"), icon: "" },
  ],
  Item: [{ id: "iDNR", name: t("app.terrain.randomItem"), icon: "" }],
};

/** The random items a drop can be: of each class, or of any, and each level (`YiI1`). */
export const randomItems: TypeChoice[] = [...itemClasses].reverse().flatMap(({ letter, key }) =>
  Array.from({ length: mostItemLevel }, (_, at) => ({
    id: `Y${letter}I${at + 1}`,
    name: t("terrain.randomItemOf", { class: t(key), level: at + 1 }),
    icon: "",
  })),
);

/** The random creeps a random group's line can hold, by level (`YYU1`). */
export const randomCreeps: TypeChoice[] = Array.from({ length: 9 }, (_, at) => ({
  id: `YYU${at + 1}`,
  name: t("terrain.randomCreepOf", { level: at + 1 }),
  icon: "",
}));

export function choiceOf(entry: TreeEntry): TypeChoice {
  return {
    id: entry.id,
    name: entry.suffix ? `${entry.name} ${entry.suffix}` : entry.name,
    icon: entry.icon,
  };
}

/** The choices whose name or id has the words typed, by name; those that start with them first. */
export function matching(choices: readonly TypeChoice[], typed: string): TypeChoice[] {
  const words = typed.trim().toLowerCase();
  const rank = (each: TypeChoice) => (each.name.toLowerCase().startsWith(words) ? 0 : 1);
  return choices
    .filter((each) => !words || `${each.name} ${each.id}`.toLowerCase().includes(words))
    .sort(
      (a, b) =>
        (words ? rank(a) - rank(b) : 0) || a.name.localeCompare(b.name) || a.id.localeCompare(b.id),
    );
}
