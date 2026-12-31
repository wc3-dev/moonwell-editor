import { icons, type Shell, type Subject, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { Folding } from "../values/index.ts";
import { commandsOf } from "./commands.ts";
import { MapSettingsEditor } from "./editor.svelte.ts";
import SettingsContents from "./SettingsContents.svelte";
import SettingsStage from "./SettingsStage.svelte";
import SettingsToolbar from "./SettingsToolbar.svelte";

/**
 * The map's settings as a subject: all that World Editor has in its Scenario menu but for the size of the map, its gameplay constants
 * and its interface.
 */
export function mapSettings(shell: Shell, lists: ObjectLists): Subject {
  const editor = new MapSettingsEditor(shell, lists);
  return {
    page: {
      id: "showMapSettings",
      keys: ["Ctrl+8"],
      name: t("mapSettings.page"),
      short: t("mapSettings.pageShort"),
      icon: icons.mapSettings,
      place: editor.placeNow,
      toolbar: view(SettingsToolbar, { editor, shell }),
      contents: view(SettingsContents, { editor }),
      stage: view(SettingsStage, { editor, folding: new Folding() }),
    },
    commands: commandsOf(editor),
    changed: ({ parts }) => (parts.mapSettings?.changes ? t("mapSettings.changed") : ""),
  };
}
