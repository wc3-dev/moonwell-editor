import { type Command, type Shell, t } from "../controls/index.ts";
import type { MapSettingsEditor } from "./editor.svelte.ts";
import { groups, sectionLooks } from "./sections.ts";

/** What opens the settings, on every page: where they were left, or on one of their sections. Only the first is in a menu. */
export function openingCommands(editor: MapSettingsEditor, shell: Shell): Command[] {
  const ready = () => shell.map !== null;
  return [
    {
      id: "mapSettings",
      menu: "file.4",
      get name() {
        return editor.title;
      },
      keys: ["Ctrl+."],
      ready,
      run: editor.openTab,
    },
    ...groups.flatMap(({ of, sections }) =>
      sections.map(
        (section): Command => ({
          id: sectionLooks[section].command,
          ...(of && { of }),
          name: sectionLooks[section].opens,
          keys: [],
          ready,
          run: () => editor.openOn(section),
        }),
      ),
    ),
  ];
}

/** The commands that count while the settings show. They are the object editor's too, and in no menu here, as the window is over those. */
export function commandsOf(editor: MapSettingsEditor): Command[] {
  const { panel, technology } = editor;
  const shows = () => editor.sheet !== null && editor.object !== null;
  const selected = () => shows() && panel.selected !== null;
  return [
    {
      id: "copy",
      name: t("command.copy"),
      keys: ["Ctrl+C"],
      ready: selected,
      boxHasIt: true,
      panelHasIt: true,
      run: () => panel.selected && panel.copy(panel.selected),
    },
    {
      id: "paste",
      name: t("command.paste"),
      keys: ["Ctrl+V"],
      ready: selected,
      boxHasIt: true,
      panelHasIt: true,
      run: () => panel.selected && panel.paste(panel.selected),
    },
    {
      id: "resetField",
      name: t("command.resetField"),
      keys: [],
      ready: () => editor.sheet !== null && panel.canReset,
      run: panel.resetSelected,
    },
    {
      id: "filterFields",
      name: t("command.filterFields"),
      keys: ["Ctrl+F"],
      ready: () => editor.canFilter,
      run: editor.filter,
    },
    {
      id: "fieldIds",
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
      name: t("command.collapseAll"),
      keys: [],
      ready: () => editor.canFilter,
      run: () => (editor.sheet ? panel.closeAll() : technology.closeAll()),
    },
    {
      id: "expandAll",
      name: t("command.expandAll"),
      keys: [],
      ready: () => editor.canFilter,
      run: () => (editor.sheet ? panel.openAll() : technology.openAll()),
    },
  ];
}
