import { on, part } from "../bridge/index.ts";
import { writeSchemas } from "./folder.ts";
import { hotkeysFile } from "./hotkeys.ts";
import { loadMemory } from "./memory.svelte.ts";
import { settingsFile } from "./settings.svelte.ts";
import { takeTheme } from "./themes/themes.svelte.ts";

const edited = { "settings.json": settingsFile, "hotkeys.json": hotkeysFile };

/** Takes a file of the folder as it is now: null when it is not there. */
function take(file: string, text: string | null, unreadable = false): void {
  if (file in edited) edited[file as keyof typeof edited].take(text, unreadable);
  else takeTheme(file, text, unreadable);
}

/**
 * Reads the user's settings, hotkeys and themes and what the editor remembers, and follows the files from here on. The page
 * shows nothing before it, as the theme is among them. It never fails: a page that cannot have the files is in the
 * defaults, and writes to none of them.
 */
export async function startSettings(): Promise<void> {
  on("settings", "changed", ({ file, text }) => take(file, text));
  try {
    const files = await part("settings").files();
    take("settings.json", files.settings);
    take("hotkeys.json", files.hotkeys);
    loadMemory(files.state);
    for (const { file, text } of files.themes) take(file, text);
    for (const file of files.unreadable) take(file, null, true);
    writeSchemas();
  } catch {
    for (const file of Object.keys(edited)) take(file, null, true);
  }
}
