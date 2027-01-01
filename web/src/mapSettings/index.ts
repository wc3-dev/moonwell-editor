import type { CampaignData } from "../campaign/index.ts";
import { type Shell, type Subject, t, type View, view } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { Folding } from "../values/index.ts";
import { commandsOf, openingCommands } from "./commands.ts";
import { MapSettingsEditor, tabId } from "./editor.svelte.ts";
import SettingsSection from "./SettingsSection.svelte";
import { type GroundSection, menuOf } from "./sections.ts";

/** What the terrain page has for the settings: its sections, and what it does once the window has closed. */
export type GroundSettings = Record<GroundSection, View> & { closed: () => void };

/**
 * The map's settings as a subject: all that World Editor has in its Scenario menu, its gameplay constants and its interface, and the
 * tileset. They have no page, but a tab in the window of the settings beside the preferences (mdlsvensson, 2026-12-31). While the user is
 * at a campaign it has the campaign's.
 */
export function mapSettings(
  shell: Shell,
  lists: ObjectLists,
  ground: GroundSettings,
  campaign: CampaignData,
): Subject {
  const editor = new MapSettingsEditor(shell, lists, campaign);
  // What was closed stays closed when the settings open again.
  const folding = new Folding();
  return {
    settings: {
      id: tabId,
      get name() {
        return editor.title;
      },
      // The core would do what is typed here with the map that opens.
      ready: () => shell.map !== null && !shell.opening,
      get groups() {
        return menuOf(editor.opened);
      },
      get shown() {
        return editor.section;
      },
      show: editor.show,
      view: view(SettingsSection, { editor, folding, ground, shell }),
      fills: true,
      closed: ground.closed,
    },
    commands: commandsOf(editor),
    everywhere: openingCommands(editor, shell),
    changed: ({ parts }) => (parts.mapSettings?.changes ? t("mapSettings.changed") : ""),
  };
}
