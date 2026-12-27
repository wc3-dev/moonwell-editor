import { type Command, t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import type { ListKind } from "./here.svelte.ts";
import { addCommands, addsName, newItems } from "./menus.ts";

/** The page's commands, with World Editor's keys. */
export function commandsOf(editor: TriggerEditor): Command[] {
  const { items } = editor;
  const acts = () => items.acted !== null;
  return [
    {
      id: "rename",
      menu: "edit.3",
      name: t("command.rename"),
      keys: ["F2"],
      ready: acts,
      run: () => items.acted && items.startRename(items.acted),
    },
    {
      id: "deleteObject",
      menu: "edit.3",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: acts,
      boxHasIt: true,
      panelHasIt: true,
      run: () => items.acted && items.askDelete(items.acted),
    },
    ...newItemCommands(editor),
    ...newFunctionCommands(editor),
    ...switchCommands(editor),
  ];
}

/** What makes a category, a trigger, a script, a comment or a variable. */
function newItemCommands(editor: TriggerEditor): Command[] {
  return newItems.map(({ kind, name, command, key }) => ({
    id: command,
    menu: "edit.4",
    name,
    keys: [key],
    ready: () => editor.item !== null && !editor.readOnly,
    boxHasIt: true,
    panelHasIt: true,
    run: () => editor.items.add(kind),
  }));
}

/** What adds an event, a condition or an action to the trigger selected. */
function newFunctionCommands(editor: TriggerEditor): Command[] {
  const adds = (kind: ListKind, key: string): Command => ({
    id: addCommands[kind],
    menu: "edit.5",
    name: addsName(kind),
    keys: [key],
    ready: () => editor.trigger !== null,
    boxHasIt: true,
    panelHasIt: true,
    run: () => editor.trigger && editor.functions.askNew(editor.trigger.id, kind),
  });
  return [adds("event", "Ctrl+E"), adds("condition", "Ctrl+D"), adds("action", "Ctrl+R")];
}

/** What turns the trigger selected on and off. */
function switchCommands(editor: TriggerEditor): Command[] {
  const switches = (option: "enabled" | "initiallyOn") => ({
    menu: "edit.6" as const,
    ready: () => editor.switchable(option) !== null,
    boxHasIt: true,
    panelHasIt: true,
    run: () => {
      const trigger = editor.switchable(option);
      return trigger && editor.items.setOptions(trigger.id, { [option]: !trigger[option] });
    },
  });
  return [
    {
      id: "enableTrigger",
      name: t("command.enableTrigger"),
      keys: ["Ctrl+I"],
      ...switches("enabled"),
    },
    {
      id: "initiallyOn",
      name: t("command.initiallyOn"),
      keys: ["Ctrl+Shift+I"],
      ...switches("initiallyOn"),
    },
  ];
}
