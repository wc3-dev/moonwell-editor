import { type Shell, type Subject, t, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { commandsOf, openingCommands } from "./commands.ts";
import { MapSettingsEditor } from "./editor.svelte.ts";
import MapSettingsDialog from "./MapSettingsDialog.svelte";

/**
 * The map's settings as a subject: all that World Editor has in its Scenario menu but for the size of the map, its gameplay constants
 * and its interface. They have a dialog and no page (mdlsvensson, 2026-12-31): each is in the Map menu.
 */
export function mapSettings(shell: Shell, lists: ObjectLists): Subject {
  const editor = new MapSettingsEditor(shell, lists);
  return {
    inDialog: {
      name: t("mapSettings.title"),
      get open() {
        return editor.isOpen;
      },
    },
    dialogs: view(MapSettingsDialog, { editor, shell }),
    commands: commandsOf(editor),
    everywhere: openingCommands(editor, shell),
    changed: ({ parts }) => (parts.mapSettings?.changes ? t("mapSettings.changed") : ""),
  };
}
