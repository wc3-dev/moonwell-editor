import CodeXml from "@lucide/svelte/icons/code-xml";
import { type Subject, t, view } from "../controls/index.ts";
import { pageId, type ScriptEditor } from "./editor.svelte.ts";
import ScriptsPage from "./ScriptsPage.svelte";

export { nameOf, ScriptEditor } from "./editor.svelte.ts";
export { isScript } from "./opened.ts";

/** The scripts of the map's triggers as a subject, each at full size. The trigger editor opens them. */
export function scripts(editor: ScriptEditor): Subject {
  return {
    page: {
      id: pageId,
      name: t("scripts.page"),
      icon: CodeXml,
      empty: () => (editor.empty ? t("scripts.noneOpen") : ""),
      view: view(ScriptsPage, { editor }),
    },
    commands: [],
  };
}
