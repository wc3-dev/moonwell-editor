import { icons, type SettingsTab, type SideGroup, t, view } from "../controls/index.ts";
import Shown from "./Preferences.svelte";
import type { EditorShell } from "./shell.svelte.ts";

/** The parts of the preferences. */
export type PreferencePart = "general" | "hotkeys" | "game";

/** The tab of the preferences in the window of the settings. */
export class Preferences implements SettingsTab {
  readonly id = "preferences";
  readonly name = t("settings.title");
  readonly groups: readonly SideGroup<PreferencePart>[] = [
    {
      entries: [
        { id: "general", name: t("settings.part.general"), icon: icons.sliders },
        { id: "hotkeys", name: t("settings.part.hotkeys"), icon: icons.keyboard },
        { id: "game", name: t("settings.part.data"), icon: icons.game },
      ],
    },
  ];
  shown = $state<PreferencePart>("general");
  readonly view;

  constructor(shell: EditorShell) {
    this.view = view(Shown, { shell });
  }

  show(part: PreferencePart): void {
    this.shown = part;
  }
}
