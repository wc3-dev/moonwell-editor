import { type MenuItem, t } from "../controls/index.ts";
import type { FilesEditor } from "./editor.svelte.ts";

/** What can be done with the files chosen. */
export function filesMenu(editor: FilesEditor): MenuItem[] {
  const { importing, moving, table } = editor;
  const off = table.problem !== "";
  const one = table.chosen.length === 1;
  return [
    { name: t("imports.copyPath"), note: editor.keyOf("copy"), run: editor.copy },
    { name: t("imports.exportMore"), note: editor.keyOf("exportFiles"), run: editor.export },
    "line",
    { name: t("menu.rename"), note: editor.keyOf("rename"), off: !one || off, run: moving.rename },
    {
      name: t("imports.replaceMore"),
      note: editor.keyOf("replaceFile"),
      off: !one || off,
      run: importing.replace,
    },
    "line",
    {
      name: t("imports.remove"),
      note: editor.keyOf("deleteObject"),
      danger: true,
      off,
      run: editor.askRemove,
    },
  ];
}

/** What can be done with a folder. */
export function folderMenu(editor: FilesEditor, folder: string): MenuItem[] {
  const { importing, moving, table } = editor;
  const off = table.problem !== "";
  const rename = () => {
    moving.renaming = { folder };
  };
  return [
    {
      name: t("imports.importFilesMore"),
      note: editor.keyOf("importFiles"),
      off,
      run: importing.files,
    },
    {
      name: t("imports.importFolderMore"),
      note: editor.keyOf("importFolder"),
      off,
      run: importing.folder,
    },
    "line",
    { name: t("imports.exportMore"), run: () => editor.exportFolder(folder) },
    { name: t("menu.rename"), off: folder === "" || off, run: rename },
    "line",
    { name: t("imports.remove"), danger: true, off, run: () => editor.removeFolder(folder) },
  ];
}
