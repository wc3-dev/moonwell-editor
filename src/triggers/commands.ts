import { type Command, t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import type { ListKind } from "./here.svelte.ts";
import { addCommands, addsName, newItems, newMenu } from "./menus.ts";

/** The page's commands. */
export function commandsOf(editor: TriggerEditor): Command[] {
  const { items } = editor;
  return [
    {
      id: "rename",
      menu: "edit.3",
      name: t("command.rename"),
      keys: ["F2"],
      ready: () => items.named !== null,
      run: () => items.named && items.startRename(items.named),
    },
    {
      id: "deleteObject",
      menu: "edit.3",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: () => items.named !== null,
      boxHasIt: true,
      panelHasIt: true,
      run: () => items.named && items.askDelete(items.named),
    },
    ...newItemCommands(editor),
    ...newFunctionCommands(editor),
    ...switchCommands(editor),
    {
      id: "filterContents",
      menu: "view.3",
      name: t("command.filterContents"),
      keys: ["Ctrl+F"],
      run: editor.filterContents,
    },
    {
      id: "triggersMap",
      menu: "view.7",
      name: t("command.triggersMap"),
      keys: ["Ctrl+Shift+M"],
      ready: () => editor.map.canShow,
      once: true,
      run: editor.map.toggle,
    },
  ];
}

/**
 * What makes a category, a trigger, a script, a comment or a variable. One key has a menu of them all under the toolbar's buttons
 * for them, and they have none of their own (mdlsvensson, 2026-12-27).
 */
function newItemCommands(editor: TriggerEditor): Command[] {
  const ready = () => editor.item !== null && !editor.readOnly;
  return [
    {
      id: "newItem",
      name: t("command.newItem"),
      keys: ["Ctrl+Shift+N"],
      ready,
      panelHasIt: true,
      run: () => editor.openMakers(newMenu(editor)),
    },
    ...newItems.map(({ kind, name, command }) => ({
      id: command,
      menu: "edit.4" as const,
      name,
      keys: [],
      ready,
      run: () => editor.items.add(kind),
    })),
  ];
}

/** What adds an event, a condition or an action to the trigger selected: one key finds all three (mdlsvensson, 2026-12-27). */
function newFunctionCommands(editor: TriggerEditor): Command[] {
  const ready = () => editor.trigger !== null;
  const adds = (kind: ListKind): Command => ({
    id: addCommands[kind],
    menu: "edit.5",
    name: addsName(kind),
    keys: [],
    ready,
    run: () => editor.trigger && editor.functions.askNew(editor.trigger.id, kind),
  });
  return [
    {
      id: "addFunction",
      menu: "edit.5",
      name: t("command.addFunction"),
      keys: ["Shift+A"],
      ready,
      run: () => editor.trigger && editor.functions.askAny(editor.trigger.id),
    },
    adds("event"),
    adds("condition"),
    adds("action"),
  ];
}

/** What turns the trigger selected on and off. */
function switchCommands(editor: TriggerEditor): Command[] {
  const switches = (option: "enabled" | "initiallyOn") => ({
    menu: "edit.6" as const,
    keys: [],
    once: true,
    ready: () => editor.switchable(option) !== null,
    run: () => {
      const trigger = editor.switchable(option);
      return trigger && editor.items.setOptions(trigger.id, { [option]: !trigger[option] });
    },
  });
  return [
    {
      id: "enableTrigger",
      name: t("command.enableTrigger"),
      ...switches("enabled"),
    },
    {
      id: "initiallyOn",
      name: t("command.initiallyOn"),
      ...switches("initiallyOn"),
    },
  ];
}
