import { editorIcons, type Subject, t, view } from "../controls/index.ts";
import { pageId, type ScriptEditor } from "./editor.svelte.ts";
import ScriptsContents from "./ScriptsContents.svelte";
import ScriptsStage from "./ScriptsStage.svelte";
import ScriptsToolbar from "./ScriptsToolbar.svelte";

export { default as CodeArea } from "./CodeArea.svelte";
export { nameOf, ScriptEditor } from "./editor.svelte.ts";
export type { Script } from "./monaco/codeEditor.ts";
export { isScript } from "./opened.ts";
export { SentTexts } from "./sentTexts.svelte.ts";
export { SharedCode } from "./sharedCode.ts";

/** The scripts of the map's triggers as a subject, each at full size. The trigger editor opens them. */
export function scripts(editor: ScriptEditor): Subject {
  return {
    page: {
      id: pageId,
      keys: ["Ctrl+5"],
      name: t("scripts.page"),
      short: t("scripts.pageShort"),
      icon: editorIcons.scripts,
      place: editor.placeNow,
      empty: () => (editor.empty ? t("scripts.noneOpen") : ""),
      toolbar: view(ScriptsToolbar, { editor }),
      contents: view(ScriptsContents, { editor }),
      stage: view(ScriptsStage, { editor }),
    },
    commands: [],
  };
}
