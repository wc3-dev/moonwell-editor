/** The icons of the tree's items, and the names and icons of a trigger's lists. */
import type { TriggerItemKind } from "../bridge/index.ts";
import { type Icon, icons, t } from "../controls/index.ts";
import type { ListKind } from "./here.svelte.ts";

export const itemIcons: Record<TriggerItemKind, Icon> = {
  root: icons.fileCode,
  category: icons.folder,
  trigger: icons.trigger,
  custom: icons.fileCode,
  script: icons.fileCode,
  comment: icons.comment,
  variable: icons.variable,
};

/** What a trigger's own lists are called, by the kind of function in them. */
export const listNames: Record<ListKind, string> = {
  event: t("triggers.events"),
  condition: t("triggers.conditions"),
  action: t("triggers.actions"),
};

/** World Editor has a flag, a question mark and an arrow for them too. */
export const functionIcons: readonly [kind: ListKind, icon: Icon][] = [
  ["event", icons.flag],
  ["condition", icons.condition],
  ["action", icons.action],
];
