import { type Command, editorIcons, type Shell, type Subject, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { ScriptEditor } from "../scripts/index.ts";
import { TriggerEditor } from "./editor.svelte.ts";
import { addCommands, addsName, newItems } from "./menus.ts";
import TriggersContents from "./TriggersContents.svelte";
import TriggersInspector from "./TriggersInspector.svelte";
import TriggersShelf from "./TriggersShelf.svelte";
import TriggersStage from "./TriggersStage.svelte";
import TriggersToolbar from "./TriggersToolbar.svelte";

/** The map's triggers as a subject: their tree, the cards of a category on a grid, and the game's functions. */
export function triggers(shell: Shell, lists: ObjectLists, scripts: ScriptEditor): Subject {
  const editor = new TriggerEditor(shell, lists, scripts);
  const acts = () => editor.acted !== null;
  // World Editor's keys.
  const adds = (kind: keyof typeof addCommands, key: string): Command => ({
    id: addCommands[kind],
    menu: "edit.5",
    name: addsName(kind),
    keys: [key],
    ready: () => editor.trigger !== null,
    boxHasIt: true,
    panelHasIt: true,
    run: () => editor.trigger && editor.functions.askNew(editor.trigger.id, kind),
  });
  const makes = newItems.map(
    ({ kind, name, command, key }): Command => ({
      id: command,
      menu: "edit.4",
      name,
      keys: [key],
      ready: () => editor.item !== null && !editor.readOnly,
      boxHasIt: true,
      panelHasIt: true,
      run: () => editor.add(kind),
    }),
  );
  const switches = (
    id: string,
    name: string,
    key: string,
    option: "enabled" | "initiallyOn",
  ): Command => {
    const switched = () => editor.switchable(option);
    return {
      id,
      menu: "edit.6",
      name,
      keys: [key],
      ready: () => switched() !== null,
      boxHasIt: true,
      panelHasIt: true,
      run: () => {
        const trigger = switched();
        return trigger && editor.setOptions(trigger.id, { [option]: !trigger[option] });
      },
    };
  };
  return {
    page: {
      id: "showTriggers",
      keys: ["F4"],
      name: t("triggers.page"),
      short: t("triggers.pageShort"),
      icon: editorIcons.triggers,
      toolbar: view(TriggersToolbar, { editor }),
      contents: view(TriggersContents, { editor }),
      stage: view(TriggersStage, { editor }),
      shelf: view(TriggersShelf, { editor }),
      inspector: view(TriggersInspector, { editor }),
    },
    commands: [
      {
        id: "rename",
        menu: "edit.3",
        name: t("command.rename"),
        keys: ["F2"],
        ready: acts,
        run: () => editor.acted && editor.startRename(editor.acted),
      },
      {
        id: "deleteObject",
        menu: "edit.3",
        name: t("command.delete"),
        keys: ["Delete"],
        ready: acts,
        boxHasIt: true,
        panelHasIt: true,
        run: () => editor.acted && editor.askDelete(editor.acted),
      },
      ...makes,
      adds("event", "Ctrl+E"),
      adds("condition", "Ctrl+D"),
      adds("action", "Ctrl+R"),
      switches("enableTrigger", t("command.enableTrigger"), "Ctrl+I", "enabled"),
      switches("initiallyOn", t("command.initiallyOn"), "Ctrl+Shift+I", "initiallyOn"),
    ],
    changed: ({ parts }) => (parts.triggers?.changes ? t("triggers.changed") : ""),
    usedBy: { find: editor.usesOf, show: editor.go },
  };
}
