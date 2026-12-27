import { objectRules } from "../bridge/index.ts";
import { type Command, t } from "../controls/index.ts";
import { kindLooks } from "../lists/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";

/** The page's commands. */
export function commandsOf(editor: ObjectEditor): Command[] {
  const { panel, actions } = editor;
  const shows = () => editor.object !== null;
  return [
    {
      id: "newObject",
      menu: "edit.2",
      name: t("command.newObject"),
      keys: ["Ctrl+Shift+N"],
      run: actions.startNew,
    },
    {
      id: "copyObject",
      menu: "edit.2",
      name: t("command.copyObject"),
      keys: ["Ctrl+D"],
      ready: shows,
      run: actions.copyNow,
    },
    {
      id: "copy",
      menu: "edit.3",
      name: t("command.copy"),
      keys: ["Ctrl+C"],
      ready: shows,
      boxHasIt: true,
      panelHasIt: true,
      run: editor.copy,
    },
    {
      id: "paste",
      menu: "edit.3",
      name: t("command.paste"),
      keys: ["Ctrl+V"],
      boxHasIt: true,
      panelHasIt: true,
      run: editor.paste,
    },
    {
      id: "rename",
      menu: "edit.3",
      name: t("command.rename"),
      keys: ["F2"],
      ready: shows,
      run: editor.rename,
    },
    {
      id: "deleteObject",
      menu: "edit.3",
      name: t("command.delete"),
      keys: ["Delete"],
      ready: shows,
      boxHasIt: true,
      panelHasIt: true,
      run: actions.askDelete,
    },
    {
      id: "filterFields",
      menu: "view.3",
      name: t("command.filterFields"),
      keys: ["Ctrl+F"],
      ready: shows,
      run: panel.focusFilter,
    },
    {
      id: "fieldIds",
      menu: "view.3",
      name: t("command.fieldIds"),
      keys: [],
      once: true,
      run: () => {
        panel.showIds = !panel.showIds;
      },
    },
    {
      id: "resetField",
      menu: "edit.4",
      name: t("command.resetField"),
      keys: [],
      ready: () => panel.canReset,
      run: panel.resetSelected,
    },
    {
      id: "changedOnly",
      menu: "view.3",
      name: t("command.changedOnly"),
      keys: [],
      once: true,
      run: () => {
        panel.changedOnly = !panel.changedOnly;
      },
    },
    {
      id: "clearFilters",
      menu: "view.3",
      name: t("command.clearFilters"),
      keys: [],
      run: panel.clearFilters,
    },
    {
      id: "collapseAll",
      menu: "view.4",
      name: t("command.collapseAll"),
      keys: [],
      run: panel.closeAll,
    },
    { id: "expandAll", menu: "view.4", name: t("command.expandAll"), keys: [], run: panel.openAll },
    ...objectRules.kinds.map((kind) => ({
      id: `kind${kind.charAt(0).toUpperCase()}${kind.slice(1)}`,
      name: t("command.showKind", { kind: kindLooks[kind].many }),
      keys: [],
      menu: "view.5" as const,
      run: () => editor.openKind(kind),
    })),
  ];
}
