/** The lines of an AI's lists as the stage shows them: what each is of, and what stands in its columns. */
import Castle from "@lucide/svelte/icons/castle";
import Crown from "@lucide/svelte/icons/crown";
import FlagTriangleRight from "@lucide/svelte/icons/flag-triangle-right";
import Handshake from "@lucide/svelte/icons/handshake";
import House from "@lucide/svelte/icons/house";
import HousePlus from "@lucide/svelte/icons/house-plus";
import PawPrint from "@lucide/svelte/icons/paw-print";
import Plane from "@lucide/svelte/icons/plane";
import Split from "@lucide/svelte/icons/split";
import Swords from "@lucide/svelte/icons/swords";
import Users from "@lucide/svelte/icons/users";
import {
  type AiGroupView,
  type AiList,
  type AiTargetKind,
  type AiTargetLine,
  type AiView,
  type AiWhenView,
  aiRules,
  type FunctionView,
  type Kind,
} from "../bridge/index.ts";
import { type Icon, t, tCount } from "../controls/index.ts";
import { textOf } from "../functions/index.ts";
import { fullName, iconPath, type ObjectLists } from "../lists/index.ts";
import {
  heroNames,
  quantityText,
  type Section,
  targetNames,
  townName,
  workersText,
} from "./texts.ts";

/** What a type is called and looks like. */
export type Look = {
  name: string;
  /** The path of its icon in the game; "" for none. */
  icon: string;
  /** The page's own icon for what has none in the game. */
  sign?: Icon;
};

/** A line of a list. */
export type LineRow = {
  look: Look;
  /** What stands in the columns after its name. */
  cells: string[];
};

export type Column = {
  name: string;
  /** Its width in the grid. */
  width: string;
};

export const resourceNames = { gold: t("ai.resource.gold"), lumber: t("ai.resource.lumber") };

export const resourceIcons = {
  gold: "UI\\Feedback\\Resources\\ResourceGold.blp",
  lumber: "UI\\Feedback\\Resources\\ResourceLumber.blp",
};

const targetSigns: Record<AiTargetKind, Icon> = {
  alliance: Handshake,
  expansion: HousePlus,
  majorAssault: Swords,
  enemyExpansion: House,
  anyTown: Castle,
  creepCamp: PawPrint,
  purchaseZeppelin: Plane,
};

/** The columns of each list, after the number of the line. The first is what the line is of. */
export const columns: Record<AiList, Column[]> = {
  builds: [
    { name: t("ai.column.build"), width: "minmax(140px,2fr)" },
    { name: t("ai.column.total"), width: "60px" },
    { name: t("ai.column.town"), width: "minmax(70px,1fr)" },
    { name: t("ai.column.when"), width: "minmax(80px,1.4fr)" },
  ],
  harvests: [
    { name: t("ai.column.harvest"), width: "minmax(100px,1fr)" },
    { name: t("ai.column.workers"), width: "minmax(80px,1fr)" },
    { name: t("ai.column.town"), width: "minmax(70px,1fr)" },
    { name: t("ai.column.when"), width: "minmax(80px,1.4fr)" },
  ],
  targets: [
    { name: t("ai.column.target"), width: "minmax(180px,2fr)" },
    { name: t("ai.column.when"), width: "minmax(80px,1.4fr)" },
  ],
  groups: [
    { name: t("ai.column.group"), width: "minmax(120px,1fr)" },
    { name: t("ai.column.units"), width: "minmax(140px,2fr)" },
    { name: t("ai.column.waves"), width: "70px" },
  ],
  units: [
    { name: t("ai.column.unit"), width: "minmax(140px,2fr)" },
    { name: t("ai.column.quantity"), width: "minmax(80px,1fr)" },
    { name: t("ai.column.when"), width: "minmax(80px,1.4fr)" },
  ],
  waves: [
    { name: t("ai.column.group"), width: "minmax(140px,2fr)" },
    { name: t("ai.column.delay"), width: "90px" },
    { name: t("ai.column.repeats"), width: "minmax(80px,1fr)" },
  ],
  conditions: [
    { name: t("ai.column.condition"), width: "minmax(120px,1fr)" },
    { name: t("ai.column.asks"), width: "minmax(180px,3fr)" },
    { name: t("ai.column.uses"), width: "70px" },
  ],
};

/** The icon of a condition. */
export const conditionSign: Icon = Split;

/** What a condition asks, in words. One that asks nothing always holds. */
export const asksText = (asks: FunctionView | null): string =>
  asks ? textOf(asks) : t("ai.asksNothing");

/** Says what the types and the conditions of an AI are called. */
export class Names {
  readonly #ai: AiView;
  readonly #lists: Pick<ObjectLists, "find">;

  constructor(ai: AiView, lists: Pick<ObjectLists, "find">) {
    this.#ai = ai;
    this.#lists = lists;
  }

  /** A type by its id, or a hero by the order it is trained in. */
  of(kind: Kind, code: string): Look {
    const hero = heroNames[code];
    if (hero) return { name: hero, icon: "", sign: Crown };
    if (code === "") return { name: t("ai.none"), icon: "" };
    const entry = this.#lists.find(kind, code);
    if (entry) return { name: fullName(entry), icon: iconPath(entry) };
    // One that only the AI knows, from object data of its own.
    return { name: this.#ai.names[code] ?? code, icon: "" };
  }

  /** A hero with what it is now, where the AI is sure of it. */
  expansion(): Look {
    return { name: t("ai.expansion"), icon: this.of("unit", this.#ai.hall).icon, sign: HousePlus };
  }

  target({ kind, from, to, flyers }: AiTargetLine): Look {
    const name = targetNames[kind];
    const strength = flyers ? "ai.target.strengthFlyers" : "ai.target.strength";
    return {
      name: kind === "creepCamp" ? `${name} ${t(strength, { from, to })}` : name,
      icon: "",
      sign: targetSigns[kind],
    };
  }

  when({ condition, asks }: AiWhenView): string {
    if (condition === aiRules.ownCondition) return asksText(asks);
    return this.#ai.conditions.find(({ id }) => id === condition)?.name ?? "";
  }

  /** A group by its number; a file can have a wave of one that is not there. */
  group(id: number): string {
    return this.#ai.groups.find((group) => group.id === id)?.name ?? t("ai.noGroup");
  }
}

/**
 * What tells the lines of a list apart, as a text for each: what the core has of the line itself, and not what follows from the others.
 * For the units, those of the group that is opened.
 */
export function textsOf(ai: AiView, list: AiList, group: AiGroupView | null): string[] {
  if (list === "groups" || list === "conditions") return ai[list].map(({ id }) => `${id}`);
  if (list === "waves") return ai.waves.map(({ line }) => JSON.stringify(line));
  const lines = list === "units" ? (group?.units ?? []) : ai[list];
  return lines.map(({ line, when }) => JSON.stringify([line, when]));
}

/** The lines of a list. For the units of a group, that is the one of the number. */
export function rowsOf(
  ai: AiView,
  names: Names,
  list: Exclude<Section, "general" | "heroes"> | "units",
  group: number | null,
): LineRow[] {
  switch (list) {
    case "builds":
      return ai.builds.map(({ line, count, when }) => ({
        look: line.kind === "expansion" ? names.expansion() : names.of(line.kind, line.code),
        cells: [`${count}`, townName(line.town), names.when(when)],
      }));
    case "harvests":
      return ai.harvests.map(({ line, when }) => ({
        look: { name: resourceNames[line.resource], icon: resourceIcons[line.resource] },
        cells: [workersText(line.workers), townName(line.town), names.when(when)],
      }));
    case "targets":
      return ai.targets.map(({ line, when }) => ({
        look: names.target(line),
        cells: [names.when(when)],
      }));
    case "groups":
      return ai.groups.map(({ name, units, waves }) => ({
        look: { name, icon: "", sign: Users },
        cells: [
          units.map(({ line }) => names.of("unit", line.code).name).join(", ") || t("ai.noUnits"),
          `${waves}`,
        ],
      }));
    case "units":
      return (ai.groups.find(({ id }) => id === group)?.units ?? []).map(({ line, when }) => ({
        look: names.of("unit", line.code),
        cells: [quantityText(line), names.when(when)],
      }));
    case "waves":
      return ai.waves.map(({ line, repeated }) => ({
        look: { name: names.group(line.group), icon: "", sign: FlagTriangleRight },
        cells: [t("ai.seconds", { seconds: line.delay }), repeated ? t("ai.repeats") : ""],
      }));
    default:
      return ai.conditions.map(({ name, asks, uses }) => ({
        look: { name, icon: "", sign: conditionSign },
        cells: [asksText(asks), tCount("ai.uses", uses)],
      }));
  }
}
