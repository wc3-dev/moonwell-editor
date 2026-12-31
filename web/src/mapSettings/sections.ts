/** What the map's settings are in: the groups that the contents list, each of which the stage shows by itself. */
import type { SettingSheet, TechnologyKind } from "../bridge/index.ts";
import { type Icon, icons, kindIcons, mapIcons, t } from "../controls/index.ts";

/** Those that are tables of their own: the others are single settings, as an object's fields. */
type PlayerTable = "players" | "forces" | "priorities";
export type Section = SettingSheet | PlayerTable | TechnologyKind;

/** How a section shows. */
type Look = { name: string; icon: Icon };

export const sectionLooks: Record<Section, Look> = {
  description: { name: t("mapSettings.description"), icon: icons.fileText },
  options: { name: t("mapSettings.options"), icon: icons.sliders },
  water: { name: t("mapSettings.water"), icon: icons.water },
  loadingScreen: { name: t("mapSettings.loadingScreen"), icon: icons.image },
  preferences: { name: t("mapSettings.preferences"), icon: icons.eye },
  postProcessing: { name: t("mapSettings.postProcessing"), icon: icons.glow },
  players: { name: t("mapSettings.players"), icon: icons.player },
  forces: { name: t("mapSettings.forces"), icon: icons.alliance },
  priorities: { name: t("mapSettings.priorities"), icon: mapIcons.startLocation },
  techtree: { name: t("mapSettings.techtree"), icon: kindIcons.unit },
  abilities: { name: t("mapSettings.abilities"), icon: kindIcons.ability },
  upgrades: { name: t("mapSettings.upgrades"), icon: kindIcons.upgrade },
  constants: { name: t("mapSettings.constants"), icon: icons.game },
  interface: { name: t("mapSettings.interface"), icon: icons.dialog },
};

/** The sections under their headings, in the order of World Editor's menu. */
export const groups: readonly { name: string; sections: readonly Section[] }[] = [
  {
    name: t("mapSettings.group.map"),
    sections: ["description", "options", "water", "loadingScreen", "preferences", "postProcessing"],
  },
  { name: t("mapSettings.group.players"), sections: ["players", "forces", "priorities"] },
  { name: t("mapSettings.group.technology"), sections: ["techtree", "abilities", "upgrades"] },
  { name: t("mapSettings.group.game"), sections: ["constants", "interface"] },
];

export const sections: readonly Section[] = groups.flatMap(({ sections }) => sections);

const tables: readonly Section[] = ["players", "forces", "priorities"];
const technologies: readonly Section[] = ["techtree", "abilities", "upgrades"];

/** The group of settings that a section is; null for a table. */
export const sheetOf = (section: Section): SettingSheet | null =>
  tables.includes(section) || technologies.includes(section) ? null : (section as SettingSheet);

/** What of the technology a section is; null for any other. */
export const technologyOf = (section: Section): TechnologyKind | null =>
  technologies.includes(section) ? (section as TechnologyKind) : null;
