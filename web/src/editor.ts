import { mount } from "svelte";
import { ai } from "./ai/index.ts";
import { type Connection, connect, followFaults, logFault } from "./bridge/index.ts";
import { CampaignData, campaign } from "./campaign/index.ts";
import { console } from "./console/index.ts";
import type { Shell, Subject } from "./controls/index.ts";
import { files } from "./files/index.ts";
import { ObjectLists } from "./lists/index.ts";
import { mapSettings } from "./mapSettings/index.ts";
import { objects } from "./objects/index.ts";
import { ScriptEditor, SharedCode, scripts } from "./scripts/index.ts";
import { startSettings } from "./settings/index.ts";
import { EditorShell, Window } from "./shell/index.ts";
import { sounds } from "./sounds/index.ts";
import { terrain } from "./terrain/index.ts";
import { triggers } from "./triggers/index.ts";

/**
 * The subjects, in the order the switch at the top has their pages, the campaign's own at its end. Those that say so are for a map alone,
 * or for a campaign; both open on their first. The settings have no page, and show what the first has for them. This is the one place that
 * lists them.
 */
export function subjects(shell: Shell): Subject[] {
  const lists = new ObjectLists(shell);
  const code = new SharedCode();
  const ownOfCampaign = new CampaignData(shell);
  const scriptEditor = new ScriptEditor(shell, code);
  const map = terrain(shell, lists);
  return [
    map,
    triggers(shell, lists, scriptEditor),
    objects(shell, lists),
    sounds(shell),
    scripts(scriptEditor),
    files(shell),
    ai(shell, lists, code),
    campaign(shell, ownOfCampaign),
    mapSettings(shell, lists, map.ground, ownOfCampaign),
  ];
}

/**
 * Puts the editor in an element of the page, over the connection it is handed. The settings come first, so nothing shows
 * before its theme is known.
 */
export async function startEditor(
  connection: Connection,
  target: HTMLElement,
): Promise<Record<string, unknown>> {
  connect(connection);
  followFaults(logFault);
  await startSettings();
  const shell = new EditorShell(subjects, console);
  void shell.start();
  return mount(Window, { target, props: { shell } });
}
