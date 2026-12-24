import { type Panel, type Shell, t, view } from "../controls/index.ts";
import ShellSetting from "./ShellSetting.svelte";
import TerminalPanel from "./TerminalPanel.svelte";
import { Terminals } from "./terminals.svelte.ts";

/** The computer's shells in a panel under the pages (mdlsvensson, 2026-11-01). They start in the open map's folder. */
export function terminal(shell: Shell): Panel {
  const terminals = new Terminals(shell);
  return {
    name: t("terminal.label"),
    toggle: {
      id: "terminal",
      name: t("command.terminal"),
      keys: ["Ctrl+`", "Ctrl+Ö"],
      run: terminals.toggle,
    },
    view: view(TerminalPanel, { terminals }),
    setting: view(ShellSetting, {}),
  };
}
