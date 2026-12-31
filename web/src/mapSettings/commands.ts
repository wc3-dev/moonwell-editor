import { type Command, t } from "../controls/index.ts";
import type { MapSettingsEditor } from "./editor.svelte.ts";

/** The page's commands. Those for the fields are the object editor's too. */
export function commandsOf(editor: MapSettingsEditor): Command[] {
  const { panel, players, technology } = editor;
  const shows = () => editor.sheet !== null && editor.object !== null;
  const selected = () => shows() && panel.selected !== null;
  return [
    {
      id: "addForce",
      menu: "edit.2",
      name: t("command.addForce"),
      keys: [],
      ready: () => editor.section === "forces" && players.editable && !!players.view?.customForces,
      run: players.addForce,
    },
    {
      id: "copy",
      menu: "edit.3",
      name: t("command.copy"),
      keys: ["Ctrl+C"],
      ready: selected,
      boxHasIt: true,
      panelHasIt: true,
      run: () => panel.selected && panel.copy(panel.selected),
    },
    {
      id: "paste",
      menu: "edit.3",
      name: t("command.paste"),
      keys: ["Ctrl+V"],
      ready: selected,
      boxHasIt: true,
      panelHasIt: true,
      run: () => panel.selected && panel.paste(panel.selected),
    },
    {
      id: "resetField",
      menu: "edit.4",
      name: t("command.resetField"),
      keys: [],
      ready: () => editor.sheet !== null && panel.canReset,
      run: panel.resetSelected,
    },
    {
      id: "resetSettings",
      menu: "edit.4",
      name: t("command.resetSettings"),
      keys: [],
      ready: () => editor.canReset,
      run: editor.reset,
    },
    {
      id: "filterFields",
      menu: "view.3",
      name: t("command.filterFields"),
      keys: ["Ctrl+F"],
      ready: () => editor.canFilter,
      run: editor.filter,
    },
    {
      id: "fieldIds",
      menu: "view.3",
      name: t("command.fieldIds"),
      keys: [],
      once: true,
      ready: shows,
      run: () => {
        panel.showIds = !panel.showIds;
      },
    },
    {
      id: "changedOnly",
      menu: "view.3",
      name: t("command.changedOnly"),
      keys: [],
      once: true,
      ready: () => editor.canFilter,
      run: () => {
        const narrowed = technology.kind ? technology : panel;
        narrowed.changedOnly = !narrowed.changedOnly;
      },
    },
    {
      id: "clearFilters",
      menu: "view.3",
      name: t("command.clearFilters"),
      keys: [],
      ready: () => editor.canFilter,
      run: () => {
        if (editor.sheet) panel.clearFilters();
        else [technology.filter, technology.changedOnly] = ["", false];
      },
    },
    {
      id: "collapseAll",
      menu: "view.4",
      name: t("command.collapseAll"),
      keys: [],
      ready: () => editor.canFilter,
      run: () => (editor.sheet ? panel.closeAll() : technology.closeAll()),
    },
    {
      id: "expandAll",
      menu: "view.4",
      name: t("command.expandAll"),
      keys: [],
      ready: () => editor.canFilter,
      run: () => (editor.sheet ? panel.openAll() : technology.openAll()),
    },
  ];
}
