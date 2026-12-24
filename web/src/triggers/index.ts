import Workflow from "@lucide/svelte/icons/workflow";
import { type Shell, type Subject, t, tCount, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { ScriptEditor } from "../scripts/index.ts";
import { TriggerEditor } from "./editor.svelte.ts";
import TriggersPage from "./TriggersPage.svelte";

/** The map's triggers as a subject: their tree, and the cards of a category on a grid. */
export function triggers(shell: Shell, lists: ObjectLists, scripts: ScriptEditor): Subject {
  const editor = new TriggerEditor(shell, lists, scripts);
  const acts = () => editor.acted !== null;
  return {
    page: {
      id: "showTriggers",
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
    ],
    changed: ({ parts }) =>
      parts.triggers?.changes ? tCount("triggers.changed", parts.triggers.changes) : "",
  };
}
