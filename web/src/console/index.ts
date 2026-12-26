import { type Console, type Shell, t, view } from "../controls/index.ts";
import ConsolePanel from "./ConsolePanel.svelte";
import ShellSetting from "./ShellSetting.svelte";
import { Terminals } from "./terminals.svelte.ts";

/** What is wrong with the map, and the computer's shells (mdlsvensson, 2026-11-01), which start in the open map's folder. */
export function console(shell: Shell): Console {
  const terminals = new Terminals(shell);
  const { play } = terminals;
  return {
    get open() {
      return terminals.open;
    },
    get playing() {
      return play.running;
    },
    commands: [
      {
        id: "terminal",
        name: t("command.terminal"),
        keys: ["Ctrl+`", "Ctrl+Ö"],
        menu: "view.8",
        run: terminals.toggle,
      },
      {
        id: "console",
        name: t("command.console"),
        keys: [],
        menu: "view.8",
        run: terminals.toggleOpen,
      },
      // World Editor's key.
      {
        id: "play",
        name: t("command.play"),
        keys: ["Ctrl+F9"],
        menu: "map.4",
        ready: () => shell.map !== null && !play.starting,
        run: play.start,
      },
      {
        id: "stopGame",
        name: t("command.stopGame"),
        keys: [],
        menu: "map.4",
        ready: () => play.running,
        run: play.stop,
      },
    ],
    close: () => {
      terminals.open = false;
    },
    showProblems: () => terminals.show("problems"),
    view: view(ConsolePanel, { terminals }),
    setting: view(ShellSetting, {}),
  };
}
