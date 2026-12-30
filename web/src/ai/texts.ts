/** What the page calls the parts of an AI, in World Editor's words. */
import {
  type AiOptions,
  type AiRace,
  type AiRole,
  type AiTargetKind,
  aiRules,
} from "../bridge/index.ts";
import { t } from "../controls/index.ts";

/** The parts of an AI, each with its own stage. */
export const sections = [
  "general",
  "heroes",
  "builds",
  "harvests",
  "targets",
  "groups",
  "waves",
  "conditions",
] as const;
export type Section = (typeof sections)[number];

export const sectionNames: Record<Section, string> = {
  general: t("ai.section.general"),
  heroes: t("ai.section.heroes"),
  builds: t("ai.section.builds"),
  harvests: t("ai.section.harvests"),
  targets: t("ai.section.targets"),
  groups: t("ai.section.groups"),
  waves: t("ai.section.waves"),
  conditions: t("ai.section.conditions"),
};

export const raceNames: Record<AiRace, string> = {
  human: t("ai.race.human"),
  orc: t("ai.race.orc"),
  undead: t("ai.race.undead"),
  nightElf: t("ai.race.nightElf"),
  custom: t("ai.race.custom"),
};
export const races: readonly AiRace[] = ["human", "orc", "undead", "nightElf", "custom"];

/** What an AI does or does not do, in World Editor's order, with what it says of each. */
export const options: { of: AiOptions; name: string; hint: string }[] = [
  { of: "setPlayerName", name: t("ai.option.setPlayerName"), hint: t("ai.hint.setPlayerName") },
  { of: "melee", name: t("ai.option.melee"), hint: t("ai.hint.melee") },
  { of: "defendUsers", name: t("ai.option.defendUsers"), hint: t("ai.hint.defendUsers") },
  { of: "randomPaths", name: t("ai.option.randomPaths"), hint: t("ai.hint.randomPaths") },
  { of: "targetHeroes", name: t("ai.option.targetHeroes"), hint: t("ai.hint.targetHeroes") },
  {
    of: "repairStructures",
    name: t("ai.option.repairStructures"),
    hint: t("ai.hint.repairStructures"),
  },
  { of: "heroesFlee", name: t("ai.option.heroesFlee"), hint: t("ai.hint.heroesFlee") },
  { of: "unitsFlee", name: t("ai.option.unitsFlee"), hint: t("ai.hint.unitsFlee") },
  { of: "groupsFlee", name: t("ai.option.groupsFlee"), hint: t("ai.hint.groupsFlee") },
  { of: "haveNoMercy", name: t("ai.option.haveNoMercy"), hint: t("ai.hint.haveNoMercy") },
  { of: "ignoreInjured", name: t("ai.option.ignoreInjured"), hint: t("ai.hint.ignoreInjured") },
  { of: "removeInjuries", name: t("ai.option.removeInjuries"), hint: t("ai.hint.removeInjuries") },
  { of: "takeItems", name: t("ai.option.takeItems"), hint: t("ai.hint.takeItems") },
  { of: "buyItems", name: t("ai.option.buyItems"), hint: t("ai.hint.buyItems") },
  { of: "slowHarvesting", name: t("ai.option.slowHarvesting"), hint: t("ai.hint.slowHarvesting") },
  {
    of: "allowHomeChanges",
    name: t("ai.option.allowHomeChanges"),
    hint: t("ai.hint.allowHomeChanges"),
  },
  { of: "smartArtillery", name: t("ai.option.smartArtillery"), hint: t("ai.hint.smartArtillery") },
];

export const roles: { of: AiRole; name: string }[] = [
  { of: "goldWorker", name: t("ai.role.goldWorker") },
  { of: "lumberWorker", name: t("ai.role.lumberWorker") },
  { of: "hall", name: t("ai.role.hall") },
  { of: "mine", name: t("ai.role.mine") },
];

export const targetNames: Record<AiTargetKind, string> = {
  alliance: t("ai.target.alliance"),
  expansion: t("ai.target.expansion"),
  majorAssault: t("ai.target.majorAssault"),
  enemyExpansion: t("ai.target.enemyExpansion"),
  anyTown: t("ai.target.anyTown"),
  creepCamp: t("ai.target.creepCamp"),
  purchaseZeppelin: t("ai.target.purchaseZeppelin"),
};
export const targets = Object.keys(targetNames) as AiTargetKind[];

export const heroNames: Record<string, string> = {
  [aiRules.firstHero]: t("ai.hero.first"),
  [aiRules.secondHero]: t("ai.hero.second"),
  [aiRules.thirdHero]: t("ai.hero.third"),
};

/** A town by its number, as the lists have it. */
export function townName(town: number): string {
  if (town === aiRules.mainTown) return t("ai.town.main");
  if (town > aiRules.mainTown) return t("ai.town.expansion", { number: town });
  if (town <= aiRules.firstMine) return t("ai.town.mine", { number: aiRules.firstMine - town + 1 });
  return t("ai.town.any");
}

/** Every town a line can be for. */
export const towns: readonly { of: number; name: string }[] = [
  aiRules.anyTown,
  aiRules.mainTown,
  ...Array.from({ length: aiRules.mostTowns }, (_, at) => at + 1),
  ...Array.from({ length: aiRules.mostTowns }, (_, at) => aiRules.firstMine - at),
].map((of) => ({ of, name: townName(of) }));

/** How many workers a line has. */
export function workersText(workers: number): string {
  if (workers === aiRules.allWorkers) return t("ai.workers.all");
  return workers === aiRules.workersNotAttacking ? t("ai.workers.notAttacking") : `${workers}`;
}

/** The ways to say how many units of a type are in a group. */
export const quantities = ["all", "fixed", "atLeast", "range", "allBut"] as const;
export type Quantity = (typeof quantities)[number];

export const quantityNames: Record<Quantity, string> = {
  all: t("ai.quantity.all"),
  fixed: t("ai.quantity.fixed"),
  atLeast: t("ai.quantity.atLeast"),
  range: t("ai.quantity.range"),
  allBut: t("ai.quantity.allBut"),
};

export function quantityOf({ min, max }: { min: number; max: number }): Quantity {
  const all = aiRules.allUnits;
  if (min === all) return max === all ? "all" : "allBut";
  if (max === all) return "atLeast";
  return min === max ? "fixed" : "range";
}

/** How many units of a type are in a group. */
export function quantityText(line: { min: number; max: number }): string {
  const { min, max } = line;
  switch (quantityOf(line)) {
    case "all":
      return t("ai.quantity.all");
    case "fixed":
      return `${min}`;
    case "atLeast":
      return t("ai.quantity.atLeastText", { min });
    case "range":
      return `${min}–${max}`;
    default:
      return t("ai.quantity.allButText", { max });
  }
}

/** The numbers that another way to say how many starts with. */
export function quantityFrom(
  { min, max }: { min: number; max: number },
  to: Quantity,
): { min: number; max: number } {
  const all = aiRules.allUnits;
  // The numbers there are go on, whichever of the two they were.
  const least = min !== all ? min : max !== all ? max : 1;
  const most = max !== all ? max : least;
  switch (to) {
    case "all":
      return { min: all, max: all };
    case "fixed":
      return { min: least, max: least };
    case "atLeast":
      return { min: least, max: all };
    case "range": {
      const from = Math.min(least, aiRules.mostUnits - 1);
      return { min: from, max: Math.max(most, from + 1) };
    }
    default:
      return { min: all, max: most };
  }
}
