/** The icons of an AI's parts. */
import Crown from "@lucide/svelte/icons/crown";
import Flag from "@lucide/svelte/icons/flag";
import Hammer from "@lucide/svelte/icons/hammer";
import Pickaxe from "@lucide/svelte/icons/pickaxe";
import SlidersHorizontal from "@lucide/svelte/icons/sliders-horizontal";
import Split from "@lucide/svelte/icons/split";
import Target from "@lucide/svelte/icons/target";
import Users from "@lucide/svelte/icons/users";
import type { Icon } from "../controls/index.ts";
import type { Section } from "./texts.ts";

export const sectionIcons: Record<Section, Icon> = {
  general: SlidersHorizontal,
  heroes: Crown,
  builds: Hammer,
  harvests: Pickaxe,
  targets: Target,
  groups: Users,
  waves: Flag,
  conditions: Split,
};
