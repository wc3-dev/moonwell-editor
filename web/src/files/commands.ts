import { type Command, t } from "../controls/index.ts";
import type { FilesEditor } from "./editor.svelte.ts";

/** The page's commands. */
export function commandsOf(editor: FilesEditor): Command[] {
  const editable = () => editor.table.problem === "";
  const some = () => editor.table.chosen.length > 0;
  const one = () => editor.table.chosen.length === 1;
  return [
    {
      id: "importFiles",
      menu: "edit.2",
      name: t("command.importFiles"),
      keys: ["Ctrl+I"],
      ready: editable,
      run: editor.importing.files,
    },
    {
      id: "importFolder",
      menu: "edit.2",
      name: t("command.importFolder"),
      keys: ["Ctrl+Shift+I"],
      ready: editable,
      run: editor.importing.folder,
    },
    {
      id: "replaceFile",
      menu: "edit.2",
      name: t("command.replaceFile"),
      keys: [],
      ready: () => editable() && one(),
      run: editor.importing.replace,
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
      run: editor.moving.rename,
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
      run: editor.table.chooseAll,
    },
    {
      id: "filterFiles",
      menu: "view.3",
      name: t("command.filterFiles"),
      keys: ["Ctrl+F"],
      run: editor.table.focusFilter,
    },
    {
      id: "clearFilters",
      menu: "view.3",
      name: t("command.clearFilters"),
      keys: [],
      run: editor.table.clearFilters,
    },
  ];
}
