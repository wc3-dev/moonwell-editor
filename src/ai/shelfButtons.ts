/** What the shelf of the AI editor offers for the list on the stage. */
import FlagTriangleRight from "@lucide/svelte/icons/flag-triangle-right";
import Users from "@lucide/svelte/icons/users";
import { type AiResource, aiRules, part } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { newTarget, type OfferGroup, type TypeOf, typesFor } from "./offers.ts";
import { conditionSign, type Look, resourceIcons, resourceNames } from "./rows.ts";
import { targets } from "./texts.ts";

const messages = part("ai");

/** Adds a line to a list of the AI with an id, at a place in it. */
export type Add = (id: string, index: number) => Promise<unknown>;
export type Button = { key: string; look: Look; note?: string | undefined; add: Add };
export type Buttons = { name: string; buttons: Button[] };

type Names = NonNullable<AiEditor["names"]>;

const resources: AiResource[] = ["gold", "lumber"];
const newWorkers = 5;
const newDelay = 60;

/** The buttons in their groups; none while the AI has not loaded. */
export function offered(editor: AiEditor): Buttons[] {
  const { ai, names, list, place } = editor;
  if (!ai || !names || !place) return [];
  const lines = (buttons: Button[]) => [{ name: t("ai.offer.line"), buttons }];
  switch (list) {
    case "builds":
      return builds(editor, names);
    case "units":
      return units(editor, names);
    case "harvests":
      return lines(resources.map(harvest));
    case "targets":
      return lines(targets.map((kind) => target(kind, names)));
    case "groups":
      return lines([newGroup]);
    case "waves":
      return lines(ai.groups.map(wave));
    case "conditions":
      return [{ name: t("ai.offer.condition"), buttons: conditions(editor) }];
    default:
      return [];
  }
}

function builds({ lists, types, here }: AiEditor, names: Names): Buttons[] {
  const groups = typesFor(lists, names, types, here.finds, false);
  return ofTypes(groups, ({ kind, code }) => (id, index) => {
    return messages.addBuild({ id, index, line: { kind, code, town: aiRules.anyTown } });
  });
}

function units({ lists, types, here, groupIndex: group }: AiEditor, names: Names): Buttons[] {
  const groups = typesFor(lists, names, types, here.finds, true);
  return ofTypes(groups, ({ code }) => (id, index) => {
    return messages.addUnit({ id, group, index, line: { code, min: 1, max: 1 } });
  });
}

function ofTypes(groups: OfferGroup<TypeOf>[], add: (of: TypeOf) => Add): Buttons[] {
  return groups.map(({ name, offers }) => ({
    name,
    buttons: offers.map(({ key, of, look, note }) => ({ key, look, note, add: add(of) })),
  }));
}

function harvest(resource: AiResource): Button {
  const line = { resource, town: aiRules.mainTown, workers: newWorkers };
  return {
    key: resource,
    look: { name: resourceNames[resource], icon: resourceIcons[resource] },
    add: (id, index) => messages.addHarvest({ id, index, line }),
  };
}

function target(kind: (typeof targets)[number], names: Names): Button {
  return {
    key: kind,
    look: names.target(newTarget(kind)),
    add: (id, index) => messages.addTarget({ id, index, line: newTarget(kind) }),
  };
}

const newGroup: Button = {
  key: "new",
  look: { name: t("ai.offer.newGroup"), icon: "", sign: Users },
  add: (id, index) => messages.addGroup({ id, index }),
};

function wave({ id: group, name }: { id: number; name: string }): Button {
  return {
    key: `${group}`,
    look: { name, icon: "", sign: FlagTriangleRight },
    add: (id, index) => messages.addWave({ id, index, line: { group, delay: newDelay } }),
  };
}

function conditions({ condition }: AiEditor): Button[] {
  return condition.functions.map(({ name, title }) => ({
    key: name,
    look: { name: title, icon: "", sign: conditionSign },
    add: (id, index) => messages.addCondition({ id, index, name }),
  }));
}
