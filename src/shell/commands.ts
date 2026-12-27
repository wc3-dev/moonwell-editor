import { type AreaName, type Command, t } from "../controls/index.ts";
import { type Areas, areaNames } from "./areas.svelte.ts";
import type { EditorShell, Shown } from "./shell.svelte.ts";

/** The commands that fold an area away and bring it back. They count where the page has that area. */
export const folds: Readonly<Record<string, AreaName>> = {
  contentsPanel: "contents",
  shelfPanel: "shelf",
  inspectorPanel: "inspector",
};

export function foldCommands(areas: Areas): Command[] {
  return Object.entries(folds).map(([id, area]) => ({
    id,
    name: t("command.area", { area: areaNames[area] }),
    // The letter World Editor has for its tool palette.
    keys: area === "shelf" ? ["A"] : [],
    menu: "view.8",
    run: () => areas.toggle(area),
  }));
}

/** The shell's own commands: the open map's, the way back, and the dialogs. */
export function ownCommands(shell: EditorShell): Command[] {
  const { session, history } = shell;
  const mapOpen = () => session.map !== null;
  // While another map opens, the core would take these for that one.
  const mapStays = () => mapOpen() && !session.opening;
  const canOpen = () => shell.canOpen;
  const shows = (dialog: Shown) => () => {
    shell.dialog = dialog;
  };
  return [
    {
      id: "save",
      menu: "file.2",
      name: t("command.save"),
      keys: ["Ctrl+S"],
      ready: mapStays,
      run: session.save,
    },
    {
      id: "saveAs",
      menu: "file.2",
      name: t("command.saveAs"),
      keys: ["Ctrl+Shift+S"],
      ready: mapStays,
      run: () => session.saveAs(),
    },
    {
      id: "undo",
      menu: "edit.1",
      name: t("command.undo"),
      keys: ["Ctrl+Z"],
      ready: mapOpen,
      boxHasIt: true,
      run: session.undo,
    },
    {
      id: "redo",
      menu: "edit.1",
      name: t("command.redo"),
      keys: ["Ctrl+Y", "Ctrl+Shift+Z"],
      ready: mapOpen,
      boxHasIt: true,
      run: session.redo,
    },
    {
      id: "back",
      menu: "view.2",
      name: t("command.back"),
      keys: ["Alt+ArrowLeft"],
      ready: () => history.behind.length > 0,
      run: () => shell.walk(-1),
    },
    {
      id: "forward",
      menu: "view.2",
      name: t("command.forward"),
      keys: ["Alt+ArrowRight"],
      ready: () => history.ahead.length > 0,
      run: () => shell.walk(1),
    },
    {
      id: "settings",
      menu: "file.4",
      name: t("command.settings"),
      keys: ["F10"],
      run: shows("settings"),
    },
    {
      id: "commandPalette",
      menu: "help.1",
      name: t("command.commandPalette"),
      keys: ["Ctrl+Shift+P"],
      panelHasIt: true,
      run: shows("palette"),
    },
    {
      id: "newMap",
      menu: "file.1",
      name: t("command.newMap"),
      keys: ["Ctrl+N"],
      ready: canOpen,
      run: shows("newMap"),
    },
    {
      id: "openArchive",
      menu: "file.1",
      name: t("command.openArchive"),
      keys: ["Ctrl+O"],
      ready: canOpen,
      run: () => session.ask(true),
    },
    {
      id: "openFolder",
      menu: "file.1",
      name: t("command.openFolder"),
      keys: ["Ctrl+Shift+O"],
      ready: canOpen,
      run: () => session.ask(false),
    },
    {
      id: "reload",
      menu: "file.2",
      name: t("command.reload"),
      keys: [],
      ready: mapStays,
      run: session.askReload,
    },
    { id: "about", menu: "help.2", name: t("command.about"), keys: [], run: shows("about") },
  ];
}
