import Workflow from "@lucide/svelte/icons/workflow";
import { type Command, type Shell, type Subject, t, tCount, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { ScriptEditor } from "../scripts/index.ts";
import { TriggerEditor } from "./editor.svelte.ts";
import { addCommands, addsName } from "./menus.ts";
import TriggersPage from "./TriggersPage.svelte";

/** The map's triggers as a subject: their tree, and the cards of a category on a grid. */
export function triggers(shell: Shell, lists: ObjectLists, scripts: ScriptEditor): Subject {
  const editor = new TriggerEditor(shell, lists, scripts);
  const acts = () => editor.acted !== null;
  // World Editor's keys.
  const adds = (kind: keyof typeof addCommands, key: string): Command => ({
    id: addCommands[kind],
    name: addsName(kind),
    keys: [key],
    ready: () => editor.trigger !== null,
    boxHasIt: true,
    panelHasIt: true,
    run: () => editor.trigger && editor.functions.askNew(editor.trigger.id, kind),
  });
  return {
    page: {
      id: "showTriggers",
      keys: ["F4"],
      name: t("triggers.page"),
      icon: Workflow,
      view: view(TriggersPage, { editor }),
    },
    commands: [
      {
        id: "rename",
        name: t("command.rename"),
        keys: ["F2"],
        ready: acts,
        run: () => editor.acted && editor.startRename(editor.acted),
      },
      {
        id: "deleteObject",
        name: t("command.delete"),
        keys: ["Delete"],
        ready: acts,
        boxHasIt: true,
        panelHasIt: true,
        run: () => editor.acted && editor.askDelete(editor.acted),
      },
      {
        id: "newTrigger",
        name: t("triggers.new.trigger"),
        keys: ["Ctrl+T"],
        ready: () => editor.item !== null && !editor.readOnly,
        boxHasIt: true,
        panelHasIt: true,
        run: () => editor.add("trigger"),
      },
      adds("event", "Ctrl+E"),
      adds("condition", "Ctrl+D"),
      adds("action", "Ctrl+R"),
    ],
    changed: ({ parts }) =>
      parts.triggers?.changes ? tCount("triggers.changed", parts.triggers.changes) : "",
  };
}
