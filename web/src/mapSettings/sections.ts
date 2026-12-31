/** What the map's settings are in: the sections of their tab, each of which shows by itself. */
import type { SettingSheet, TechnologyKind } from "../bridge/index.ts";
import { type Icon, icons, kindIcons, mapIcons, type SideGroup, t } from "../controls/index.ts";

/** Those that are tables of their own: the others are single settings, as an object's fields. */
type PlayerTable = "players" | "forces" | "priorities";
/** Those of the ground, which the terrain page has. */
export type GroundSection = "size" | "tileset";
export type Section = SettingSheet | PlayerTable | TechnologyKind | GroundSection;

/** How a section shows, and the command that opens the settings on it: its id and its name. */
type Look = { name: string; icon: Icon; command: string; opens: string };

export const sectionLooks: Record<Section, Look> = {
  description: {
    name: t("mapSettings.description"),
    icon: icons.fileText,
    command: "mapDescription",
    opens: t("mapSettings.open.description"),
  },
  options: {
    name: t("mapSettings.options"),
    icon: icons.sliders,
    command: "mapOptions",
    opens: t("mapSettings.open.options"),
  },
  size: {
    name: t("mapSettings.size"),
    icon: icons.scale,
    command: "mapBounds",
    opens: t("mapSettings.open.size"),
  },
  tileset: {
    name: t("mapSettings.tileset"),
    icon: icons.paint,
    command: "mapTileset",
    opens: t("mapSettings.open.tileset"),
  },
  water: {
    name: t("mapSettings.water"),
    icon: icons.water,
    command: "mapWater",
    opens: t("mapSettings.open.water"),
  },
  loadingScreen: {
    name: t("mapSettings.loadingScreen"),
    icon: icons.image,
    command: "loadingScreen",
    opens: t("mapSettings.open.loadingScreen"),
  },
  preferences: {
    name: t("mapSettings.preferences"),
    icon: icons.eye,
    command: "mapPreferences",
    opens: t("mapSettings.open.preferences"),
  },
  postProcessing: {
    name: t("mapSettings.postProcessing"),
    icon: icons.glow,
    command: "postProcessing",
    opens: t("mapSettings.open.postProcessing"),
  },
  players: {
    name: t("mapSettings.players"),
    icon: icons.player,
    command: "mapPlayers",
    opens: t("mapSettings.open.players"),
  },
  forces: {
    name: t("mapSettings.forces"),
    icon: icons.alliance,
    command: "mapForces",
    opens: t("mapSettings.open.forces"),
  },
  priorities: {
    name: t("mapSettings.priorities"),
    icon: mapIcons.startLocation,
    command: "startPriorities",
    opens: t("mapSettings.open.priorities"),
  },
  techtree: {
    name: t("mapSettings.techtree"),
    icon: kindIcons.unit,
    command: "mapTechtree",
    opens: t("mapSettings.open.techtree"),
  },
  abilities: {
    name: t("mapSettings.abilities"),
    icon: kindIcons.ability,
    command: "mapAbilities",
    opens: t("mapSettings.open.abilities"),
  },
  upgrades: {
    name: t("mapSettings.upgrades"),
    icon: kindIcons.upgrade,
    command: "mapUpgrades",
    opens: t("mapSettings.open.upgrades"),
  },
  constants: {
    name: t("mapSettings.constants"),
    icon: icons.game,
    command: "mapConstants",
    opens: t("mapSettings.open.constants"),
  },
  interface: {
    name: t("mapSettings.interface"),
    icon: icons.dialog,
    command: "mapInterface",
    opens: t("mapSettings.open.interface"),
  },
};

/** The sections under their headings, in the order of World Editor's menu. */
export const groups: readonly { name: string; sections: readonly Section[] }[] = [
  {
    name: t("mapSettings.group.map"),
    sections: [
      "description",
      "options",
      "size",
      "tileset",
      "water",
      "loadingScreen",
      "preferences",
      "postProcessing",
    ],
  },
  { name: t("mapSettings.group.players"), sections: ["players", "forces", "priorities"] },
  { name: t("mapSettings.group.technology"), sections: ["techtree", "abilities", "upgrades"] },
  { name: t("mapSettings.group.game"), sections: ["constants", "interface"] },
];

/** The same for the menu of the tab. */
export const menu: readonly SideGroup<Section>[] = groups.map(({ name, sections }) => ({
  name,
  entries: sections.map((id) => ({ id, name: sectionLooks[id].name, icon: sectionLooks[id].icon })),
}));

export const sections: readonly Section[] = groups.flatMap(({ sections }) => sections);

const tables: readonly Section[] = ["players", "forces", "priorities"];
const technologies: readonly Section[] = ["techtree", "abilities", "upgrades"];
const grounds: readonly Section[] = ["size", "tileset"];

/** The group of settings that a section is; null for any other. */
export const sheetOf = (section: Section): SettingSheet | null =>
  [tables, technologies, grounds].some((some) => some.includes(section))
    ? null
    : (section as SettingSheet);

/** What of the ground a section is; null for any other. */
export const groundOf = (section: Section): GroundSection | null =>
  grounds.includes(section) ? (section as GroundSection) : null;

/** What of the technology a section is; null for any other. */
export const technologyOf = (section: Section): TechnologyKind | null =>
  technologies.includes(section) ? (section as TechnologyKind) : null;
