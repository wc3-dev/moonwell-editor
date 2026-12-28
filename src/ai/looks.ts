/** The icons of an AI's parts. */
import { type Icon, icons } from "../controls/index.ts";
import type { Section } from "./texts.ts";

export const sectionIcons: Record<Section, Icon> = {
  general: icons.sliders,
  heroes: icons.hero,
  builds: icons.hammer,
  harvests: icons.pickaxe,
  targets: icons.target,
  groups: icons.unitGroup,
  waves: icons.flag,
  conditions: icons.condition,
};
