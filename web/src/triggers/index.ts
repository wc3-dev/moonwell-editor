import { editorIcons, type PageSubject, type Shell, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { ScriptEditor } from "../scripts/index.ts";
import { commandsOf } from "./commands.ts";
import { TriggerEditor } from "./editor.svelte.ts";
import TriggersContents from "./TriggersContents.svelte";
import TriggersStage from "./TriggersStage.svelte";
import TriggersToolbar from "./TriggersToolbar.svelte";

/** The map's triggers as a subject: their tree, and what is selected in it over the whole stage. */
export function triggers(shell: Shell, lists: ObjectLists, scripts: ScriptEditor): PageSubject {
  const editor = new TriggerEditor(shell, lists, scripts);
  return {
    of: "map",
    page: {
      id: "showTriggers",
      keys: ["Ctrl+2"],
      name: t("triggers.page"),
      short: t("triggers.pageShort"),
      icon: editorIcons.triggers,
      place: editor.placeNow,
      toolbar: view(TriggersToolbar, { editor }),
      contents: view(TriggersContents, { editor }),
      stage: view(TriggersStage, { editor }),
    },
    commands: commandsOf(editor),
    changed: ({ parts }) => (parts.triggers?.changes ? t("triggers.changed") : ""),
    usedBy: { find: editor.usesOf, show: editor.go },
  };
}
