import { editorIcons, type PageSubject, type Shell, t, tCount, view } from "../controls/index.ts";
import { commandsOf } from "./commands.ts";
import { FilesEditor } from "./editor.svelte.ts";
import FilesContents from "./FilesContents.svelte";
import FilesDialogs from "./FilesDialogs.svelte";
import FilesInspector from "./FilesInspector.svelte";
import FilesStage from "./FilesStage.svelte";
import FilesToolbar from "./FilesToolbar.svelte";

/** The files that the map has besides its own as a subject: World Editor's Asset Manager. */
export function files(shell: Shell): PageSubject {
  const editor = new FilesEditor(shell);
  return {
    page: {
      id: "showFiles",
      keys: ["Ctrl+6"],
      name: t("imports.page"),
      short: t("imports.pageShort"),
      icon: editorIcons.assets,
      place: editor.table.placeNow,
      toolbar: view(FilesToolbar, { editor, shell }),
      contents: view(FilesContents, { editor }),
      stage: view(FilesStage, { editor }),
      inspector: view(FilesInspector, { editor, shell }),
    },
    dialogs: view(FilesDialogs, { editor }),
    importer: { bring: editor.importing.bringFor, replace: editor.importing.replaceFor },
    commands: commandsOf(editor),
    facts: editor.facts,
    changed: ({ parts }) => {
      const changes = parts.imports?.changes ?? 0;
      return changes > 0 ? tCount("imports.changed", changes) : "";
    },
  };
}
