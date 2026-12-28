/** The icons of the tree's items and their cards, and the colours of the cards' title bars. */
import type { FunctionView, TriggerItemKind } from "../bridge/index.ts";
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

/** The title bar of an item's card. */
export const itemTones: Record<TriggerItemKind, string> = {
  root: "bg-[#3c4450]",
  category: "bg-[#3a3a3a]",
  trigger: "bg-[#3c4450]",
  custom: "bg-[#2e6b6b]",
  script: "bg-[#2e6b6b]",
  comment: "bg-[#6a5f2e]",
  variable: "bg-[#5a4378]",
};

/** A function's title bar. One that holds others stands apart from what it holds. */
export function toneOf({ kind, blocks }: FunctionView): string {
  if (blocks.length > 0) return "bg-[#4c4c4c]";
  if (kind === "event") return "bg-[#8a2a2a]";
  return kind === "condition" ? "bg-[#2e6b3e]" : "bg-[#7a5a20]";
}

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
