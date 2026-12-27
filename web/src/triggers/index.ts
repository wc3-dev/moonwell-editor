import { editorIcons, type Shell, type Subject, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { ScriptEditor } from "../scripts/index.ts";
import { commandsOf } from "./commands.ts";
import { TriggerEditor } from "./editor.svelte.ts";
import TriggersContents from "./TriggersContents.svelte";
import TriggersInspector from "./TriggersInspector.svelte";
import TriggersShelf from "./TriggersShelf.svelte";
import TriggersStage from "./TriggersStage.svelte";
import TriggersToolbar from "./TriggersToolbar.svelte";

/** The map's triggers as a subject: their tree, the cards of a category on a grid, and the game's functions. */
export function triggers(shell: Shell, lists: ObjectLists, scripts: ScriptEditor): Subject {
  const editor = new TriggerEditor(shell, lists, scripts);
  return {
    page: {
      id: "showTriggers",
      keys: ["Ctrl+2"],
      name: t("triggers.page"),
      short: t("triggers.pageShort"),
      icon: editorIcons.triggers,
      toolbar: view(TriggersToolbar, { editor }),
      contents: view(TriggersContents, { editor }),
      stage: view(TriggersStage, { editor }),
      shelf: view(TriggersShelf, { editor }),
      inspector: view(TriggersInspector, { editor }),
    },
    commands: commandsOf(editor),
    changed: ({ parts }) => (parts.triggers?.changes ? t("triggers.changed") : ""),
    usedBy: { find: editor.usesOf, show: editor.go },
  };
}
