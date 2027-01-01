import { type AreaName, type Command, t, tried } from "../controls/index.ts";
import { areaNames } from "./areas.svelte.ts";
import type { EditorShell, Shown } from "./shell.svelte.ts";

/** The commands that fold an area away and bring it back. They count where the page has that area. */
export const folds: Readonly<Record<string, AreaName>> = {
  contentsPanel: "contents",
  shelfPanel: "shelf",
  inspectorPanel: "inspector",
};

/** Their keys, as in Visual Studio Code. */
const foldKeys: Readonly<Record<AreaName, string>> = {
  contents: "Ctrl+B",
  shelf: "Ctrl+J",
  inspector: "Ctrl+Alt+B",
};

export function foldCommands(shell: EditorShell): Command[] {
  return Object.entries(folds).map(([id, area]) => ({
    id,
    name: t("command.area", { area: areaNames[area] }),
    keys: [foldKeys[area]],
    menu: "view.8",
    once: true,
    run: () => shell.toggle(area),
  }));
}

/** The ways between the pages, and what leaves only the stage. */
function pageCommands(shell: EditorShell): Command[] {
  const showsPage = () => shell.page !== null;
  const goes = (id: string, name: string, key: string, by: 1 | -1): Command => ({
    id,
    menu: "view.1",
    name,
    keys: [key],
    ready: showsPage,
    run: () => shell.showNext(by),
  });
  return [
    goes("nextPage", t("command.nextPage"), "Ctrl+Tab", 1),
    goes("previousPage", t("command.previousPage"), "Ctrl+Shift+Tab", -1),
    {
      id: "stageOnly",
      menu: "view.8",
      name: t("command.stageOnly"),
      keys: ["F11"],
      ready: showsPage,
      once: true,
      run: shell.showStageOnly,
    },
  ];
}

/** The shell's own commands: the open map's, the way back, and the dialogs. */
export function ownCommands(shell: EditorShell): Command[] {
  const { session, history } = shell;
  // While another map opens, the core would take these for that one.
  const mapStays = () => session.map !== null && !session.opening;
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
      ready: mapStays,
      boxHasIt: "typed",
      run: session.undo,
    },
    {
      id: "redo",
      menu: "edit.1",
      name: t("command.redo"),
      keys: ["Ctrl+Y", "Ctrl+Shift+Z"],
      ready: mapStays,
      boxHasIt: "typed",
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
      keys: ["Ctrl+,"],
      run: () => shell.showPreferences(),
    },
    {
      id: "showHotkeys",
      menu: "help.1",
      name: t("command.showHotkeys"),
      keys: ["F1"],
      run: () => shell.showPreferences("hotkeys"),
    },
    ...pageCommands(shell),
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
      id: "joinMaps",
      menu: "file.1",
      name: t("command.joinMaps"),
      keys: [],
      ready: canOpen,
      run: shows("joinMaps"),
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
    {
      id: "openErrorLog",
      menu: "help.2",
      name: t("command.openErrorLog"),
      keys: [],
      ready: () => shell.frame.about?.hasLog === true,
      run: () => tried(shell, shell.frame.showLog),
    },
    { id: "about", menu: "help.2", name: t("command.about"), keys: [], run: shows("about") },
  ];
}
