import { type Command, t } from "../controls/index.ts";
import type { CampaignEditor } from "./editor.svelte.ts";

/** The page's commands. */
export function commandsOf(editor: CampaignEditor): Command[] {
  const editable = () => editor.editable;
  const isMap = () => editable() && editor.map !== null;
  return [
    {
      id: "addMaps",
      menu: "edit.2",
      name: t("command.addMaps"),
      keys: ["Ctrl+I"],
      ready: editable,
      run: editor.addMaps,
    },
    {
      id: "addButton",
      menu: "edit.2",
      name: t("command.addButton"),
      keys: [],
      ready: editable,
      run: editor.addButton,
    },
    {
      id: "openCampaignMap",
      menu: "edit.3",
      name: t("command.openCampaignMap"),
      keys: [],
      ready: () => editor.opened !== null,
      run: editor.openMap,
    },
    {
      id: "replaceFile",
      menu: "edit.3",
      name: t("command.replaceFile"),
      keys: [],
      ready: isMap,
      run: editor.replaceMap,
    },
    {
      id: "exportFiles",
      menu: "edit.3",
      name: t("command.exportFiles"),
      keys: ["Ctrl+E"],
      ready: () => editor.map !== null && editor.opened !== null,
      run: editor.exportMap,
    },
    {
      id: "rename",
      menu: "edit.4",
      name: t("command.rename"),
      keys: ["F2"],
      ready: isMap,
      run: editor.startRename,
    },
    {
      id: "lineUp",
      menu: "edit.4",
      name: t("command.lineUp"),
      keys: ["Alt+ArrowUp"],
      ready: () => editor.canMove(-1),
      run: () => editor.move(-1),
    },
    {
      id: "lineDown",
      menu: "edit.4",
      name: t("command.lineDown"),
      keys: ["Alt+ArrowDown"],
      ready: () => editor.canMove(1),
      run: () => editor.move(1),
    },
    {
      id: "deleteObject",
      menu: "edit.4",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: () => isMap() || (editable() && editor.button !== null),
      boxHasIt: true,
      panelHasIt: true,
      run: editor.remove,
    },
  ];
}
