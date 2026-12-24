import { mount } from "svelte";
import { type Connection, connect } from "./bridge/index.ts";
import { ObjectLists } from "./lists/index.ts";
import { objects } from "./objects/index.ts";
import { ScriptEditor, scripts } from "./scripts/index.ts";
import { startSettings } from "./settings/index.ts";
import { EditorShell, Window } from "./shell/index.ts";
import { terminal } from "./terminal/index.ts";
import { terrain } from "./terrain/index.ts";
import { triggers } from "./triggers/index.ts";

/**
 * Puts the editor in an element of the page, over the connection it is handed. This is the one place that lists the
 * subjects. The settings come first, so nothing shows before its theme is known.
 */
export async function startEditor(
  connection: Connection,
  target: HTMLElement,
): Promise<Record<string, unknown>> {
  connect(connection);
  await startSettings();
  const shell = new EditorShell((shell) => {
    const lists = new ObjectLists(shell);
    const scriptEditor = new ScriptEditor(shell);
    // A map opens on the first.
    return [
      terrain(shell, lists),
      triggers(shell, lists, scriptEditor),
      objects(shell, lists),
      scripts(scriptEditor),
    ];
  }, terminal);
  void shell.start();
  return mount(Window, { target, props: { shell } });
}
