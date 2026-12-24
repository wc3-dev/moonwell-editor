/**
 * The types that can be placed, carried or dropped, as the page offers them: the objects, and the ids that stand for one
 * picked by chance when the game starts, which are none.
 */
import { type ThingKind, type TreeEntry, thingRules } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { fullName, iconPath, type Listed } from "../lists/index.ts";
import type { Listing } from "./parts/PickList.svelte";

/** The item classes in the game's order, each with the letter its random ids have. The last is any of them. */
export const itemClasses = [
  { number: 0, letter: "i", name: t("terrain.itemClass.permanent") },
  { number: 1, letter: "j", name: t("terrain.itemClass.charged") },
  { number: 2, letter: "k", name: t("terrain.itemClass.powerUp") },
  { number: 3, letter: "l", name: t("terrain.itemClass.artifact") },
  { number: 4, letter: "m", name: t("terrain.itemClass.purchasable") },
  { number: 5, letter: "n", name: t("terrain.itemClass.campaign") },
  { number: 6, letter: "o", name: t("terrain.itemClass.miscellaneous") },
  { number: 8, letter: "Y", name: t("terrain.itemClass.any") },
];

/** The most a random item's level is. Units go to 10. */
export const mostItemLevel = 8;

/** The things to place that stand for one picked by chance. */
export const randomThings: Partial<Record<ThingKind, Listing[]>> = {
  unit: [
    listing(thingRules.randomUnit, t("terrain.randomUnit")),
    listing(thingRules.randomBuilding, t("terrain.randomBuilding")),
  ],
  item: [listing(thingRules.randomItem, t("terrain.randomItem"))],
};

function listing(id: string, name: string): Listing {
  return { key: id, name, note: id };
}

/** An object as a list has it. */
export const listingOf = (entry: TreeEntry): Listing => ({
  ...listing(entry.id, fullName(entry)),
  icon: iconPath(entry),
});

/** An id that stands for one by chance, as the picker of objects has it. */
const byChance = (kind: "item" | "unit", id: string, name: string): Listed => ({
  kind,
  entry: {
    id,
    baseId: null,
    name,
    suffix: "",
    path: [t("terrain.byChance")],
    changed: false,
    icon: "",
    iconModes: null,
    hidden: false,
  },
});

/** The things to place that stand for one picked by chance, as the picker of objects has them. */
export const randomOf = (kind: ThingKind): Listed[] =>
  (randomThings[kind] ?? []).map(({ key, name }) =>
    byChance(kind === "item" ? "item" : "unit", key, name),
  );

const upTo = (most: number) => Array.from({ length: most }, (_, at) => at + 1);

/** The random items a drop can be: of any class or one, at each level (`YiI1`). */
export const randomItems: readonly Listed[] = itemClasses.toReversed().flatMap(({ letter, name }) =>
  upTo(mostItemLevel).map((level) => {
    const text = t("terrain.randomItemOf", { class: name, level });
    return byChance("item", `Y${letter}I${level}`, text);
  }),
);

/** The random creeps a random group can hold, by their level (`YYU1`). */
export const randomCreeps: readonly Listed[] = upTo(9).map((level) =>
  byChance("unit", `YYU${level}`, t("terrain.randomCreepOf", { level })),
);

/** What of a list a text finds, by its name or id: first what starts with it, and both by name. Everything for no text. */
export function matching(items: readonly Listing[], typed: string): Listing[] {
  const text = typed.trim().toLowerCase();
  const late = ({ name }: Listing) => !name.toLowerCase().startsWith(text);
  return items
    .filter(({ key, name }) => `${name} ${key}`.toLowerCase().includes(text))
    .sort(
      (a, b) =>
        Number(late(a)) - Number(late(b)) ||
        a.name.localeCompare(b.name) ||
        a.key.localeCompare(b.key),
    );
}
