/** What the shelf has to add to a list of an AI, and what a picker of a type lists first. */
import {
  type AiBuildLine,
  type AiTargetKind,
  type AiTypes,
  aiRules,
  type Kind,
} from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import type { Listed, ObjectLists } from "../lists/index.ts";
import type { Look, Names } from "./rows.ts";

/** Something to pick, with a heading over those of the same group. */
export type Offer<Of> = { key: string; of: Of; look: Look; note?: string };
export type OfferGroup<Of> = { name: string; offers: Offer<Of>[] };

/** A type to build, train, research or attack with. */
export type TypeOf = Pick<AiBuildLine, "kind" | "code">;

const heroes = [aiRules.firstHero, aiRules.secondHero, aiRules.thirdHero];

// How many a typed text finds.
const mostFound = 40;

/** What a new target starts with: camps have a strength. */
export function newTarget(kind: AiTargetKind) {
  return { kind, from: 0, to: kind === "creepCamp" ? 9 : 0, flyers: false };
}

function groupOf(
  names: Names,
  name: string,
  types: readonly { kind: Kind; id: string }[],
): OfferGroup<TypeOf> {
  return {
    name,
    offers: types.map(({ kind, id }) => ({
      key: `${kind}:${id}`,
      of: { kind: kind === "upgrade" ? "upgrade" : "unit", code: id },
      look: names.of(kind, id),
      note: id,
    })),
  };
}

const all = (kind: Kind, ids: readonly string[] = []) => ids.map((id) => ({ kind, id }));

/**
 * The types to add to the building list, or with `attack` to a group: those of the AI's race, or any that a typed text finds.
 */
export function typesFor(
  lists: ObjectLists,
  names: Names,
  types: AiTypes | null,
  text: string,
  attack: boolean,
): OfferGroup<TypeOf>[] {
  let groups: OfferGroup<TypeOf>[];
  if (text.trim() !== "") {
    const found = lists.search(attack ? ["unit"] : ["unit", "upgrade"], text, mostFound);
    const ids = found.map(({ kind, entry }) => ({ kind, id: entry.id }));
    groups = [groupOf(names, t("ai.offer.found"), ids)];
  } else {
    const inOrder: OfferGroup<TypeOf> = {
      name: t("ai.offer.heroes"),
      offers: heroes.map((code) => ({
        key: code,
        of: { kind: "unit", code },
        look: names.of("unit", code),
      })),
    };
    const units = groupOf(names, t("ai.offer.units"), all("unit", types?.units));
    const buildings = groupOf(names, t("ai.offer.buildings"), all("unit", types?.buildings));
    buildings.offers.unshift({
      key: "expansion",
      of: { kind: "expansion", code: "" },
      look: names.expansion(),
    });
    const upgrades = groupOf(names, t("ai.offer.upgrades"), all("upgrade", types?.upgrades));
    groups = attack ? [inOrder, units] : [inOrder, buildings, units, upgrades];
  }
  return groups.filter(({ offers }) => offers.length > 0);
}

/** What a picker of a hero lists before something is typed. */
export function heroPicks(lists: ObjectLists, types: AiTypes | null): Listed[] {
  return listed(lists, "unit", types?.heroes);
}

/** The id that stands for an expansion in a picker. */
export const expansionPick = "expansion";

/** What a picker of a type lists before something is typed: the heroes in their order, and what the race has. */
export function typePicks(
  lists: ObjectLists,
  names: Names,
  types: AiTypes | null,
  attack: boolean,
): { others: Listed[]; first: Listed[] } {
  const inOrder = [...heroes, ...(attack ? [] : [expansionPick])].map((id): Listed => {
    const { name } = id === expansionPick ? names.expansion() : names.of("unit", id);
    const nothing = { baseId: null, suffix: "", changed: false, icon: "", iconModes: null };
    return { kind: "unit", entry: { ...nothing, id, name, path: [], hidden: false } };
  });
  const units = listed(lists, "unit", types?.units);
  return {
    others: inOrder,
    first: attack
      ? units
      : [
          ...listed(lists, "unit", types?.buildings),
          ...units,
          ...listed(lists, "upgrade", types?.upgrades),
        ],
  };
}

function listed(lists: ObjectLists, kind: Kind, ids: readonly string[] = []): Listed[] {
  return ids.flatMap((id) => {
    const entry = lists.find(kind, id);
    return entry ? [{ kind, entry }] : [];
  });
}
