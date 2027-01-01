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
        once: true,
        run: terminals.toggle,
      },
      {
        id: "console",
        name: t("command.console"),
        keys: [],
        menu: "view.8",
        once: true,
        run: terminals.toggleOpen,
      },
      // The top bar has a button for it, and the menus have none (mdlsvensson, 2026-12-26).
      {
        id: "play",
        name: t("command.play"),
        keys: ["F5"],
        ready: () =>
          shell.map !== null && !shell.map.info.isCampaign && !shell.opening && !play.starting,
        run: play.start,
      },
      {
        id: "stopGame",
        name: t("command.stopGame"),
        keys: ["Shift+F5"],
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
