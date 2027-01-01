import { type MenuItem, t } from "../controls/index.ts";
import type { CampaignEditor } from "./editor.svelte.ts";

const openItem = ({ keyOf, opened, openMap }: CampaignEditor): MenuItem => ({
  name: t("command.openCampaignMap"),
  note: keyOf("openCampaignMap"),
  off: opened === null,
  run: openMap,
});

/** What moves the one chosen, and what takes it away. */
const placeItems = (editor: CampaignEditor): MenuItem[] => [
  {
    name: t("command.lineUp"),
    note: editor.keyOf("lineUp"),
    off: !editor.canMove(-1),
    run: () => editor.move(-1),
  },
  {
    name: t("command.lineDown"),
    note: editor.keyOf("lineDown"),
    off: !editor.canMove(1),
    run: () => editor.move(1),
  },
  "line",
  {
    name: t("command.delete"),
    note: editor.keyOf("deleteObject"),
    danger: true,
    off: !editor.editable,
    run: editor.remove,
  },
];

/** What can be done with the map chosen. */
export const mapMenu = (editor: CampaignEditor): MenuItem[] => [
  openItem(editor),
  {
    name: t("command.addButton"),
    note: editor.keyOf("addButton"),
    off: !editor.editable,
    run: editor.addButton,
  },
  "line",
  {
    name: t("menu.rename"),
    note: editor.keyOf("rename"),
    off: !editor.editable,
    run: editor.startRename,
  },
  {
    name: t("imports.replaceMore"),
    note: editor.keyOf("replaceFile"),
    off: !editor.editable,
    run: editor.replaceMap,
  },
  {
    name: t("imports.exportMore"),
    note: editor.keyOf("exportFiles"),
    off: editor.opened === null,
    run: editor.exportMap,
  },
  "line",
  ...placeItems(editor),
];

/** What can be done with the button chosen. */
export const buttonMenu = (editor: CampaignEditor): MenuItem[] => [
  openItem(editor),
  "line",
  ...placeItems(editor),
];
