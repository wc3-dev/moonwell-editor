import {
  type Command,
  editorIcons,
  type Shell,
  type Subject,
  t,
  tCount,
  view,
} from "../controls/index.ts";
import { FilesEditor } from "./editor.svelte.ts";
import FilesContents from "./FilesContents.svelte";
import FilesDialogs from "./FilesDialogs.svelte";
import FilesInspector from "./FilesInspector.svelte";
import FilesStage from "./FilesStage.svelte";
import FilesToolbar from "./FilesToolbar.svelte";

/** The files that the map has besides its own as a subject: World Editor's Asset Manager. */
export function files(shell: Shell): Subject {
  const editor = new FilesEditor(shell);
  return {
    page: {
      id: "showFiles",
      keys: ["F12"],
      name: t("imports.page"),
      short: t("imports.pageShort"),
      icon: editorIcons.assets,
      toolbar: view(FilesToolbar, { editor, shell }),
      contents: view(FilesContents, { editor }),
      stage: view(FilesStage, { editor }),
      inspector: view(FilesInspector, { editor, shell }),
    },
    dialogs: view(FilesDialogs, { editor }),
    importer: { bring: editor.bringFor, replace: editor.replaceFor },
    commands: commandsOf(editor),
    facts: editor.facts,
    changed: ({ parts }) => {
      const changes = parts.imports?.changes ?? 0;
      return changes > 0 ? tCount("imports.changed", changes) : "";
    },
  };
}

function commandsOf(editor: FilesEditor): Command[] {
  const editable = () => editor.problem === "";
  const some = () => editor.chosen.length > 0;
  const one = () => editor.chosen.length === 1;
  return [
    {
      id: "importFiles",
      menu: "edit.2",
      name: t("command.importFiles"),
      keys: ["Ctrl+I"],
      ready: editable,
      run: editor.importFiles,
    },
    {
      id: "importFolder",
      menu: "edit.2",
      name: t("command.importFolder"),
      keys: ["Ctrl+Shift+I"],
      ready: editable,
      run: editor.importFolder,
    },
    {
      id: "replaceFile",
      menu: "edit.2",
      name: t("command.replaceFile"),
      keys: [],
      ready: () => editable() && one(),
      run: editor.replace,
    },
    {
      id: "exportFiles",
      menu: "edit.2",
      name: t("command.exportFiles"),
      keys: ["Ctrl+E"],
      ready: some,
      run: editor.export,
    },
    {
      id: "copy",
      menu: "edit.3",
      name: t("command.copy"),
      keys: ["Ctrl+C"],
      ready: some,
      boxHasIt: true,
      panelHasIt: true,
      run: editor.copy,
    },
    {
      id: "rename",
      menu: "edit.3",
      name: t("command.rename"),
      keys: ["F2"],
      ready: () => editable() && one(),
      run: editor.rename,
    },
    {
      id: "deleteObject",
      menu: "edit.3",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: () => editable() && some(),
      boxHasIt: true,
      panelHasIt: true,
      run: editor.askRemove,
    },
    {
      id: "selectAll",
      menu: "edit.3",
      name: t("command.selectAll"),
      keys: ["Ctrl+A"],
      boxHasIt: true,
      panelHasIt: true,
      run: editor.chooseAll,
    },
    {
      id: "filterFiles",
      menu: "view.3",
      name: t("command.filterFiles"),
      keys: ["Ctrl+F"],
      run: editor.focusFilter,
    },
    {
      id: "clearFilters",
      menu: "view.3",
      name: t("command.clearFilters"),
      keys: [],
      run: editor.clearFilters,
    },
  ];
}
