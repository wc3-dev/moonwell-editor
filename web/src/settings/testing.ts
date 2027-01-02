/** For the tests: the settings of a `.moonwell` folder, in place of what the core reads from the disk. */
import { forgetProblems } from "./folder.ts";
import { hotkeysFile } from "./hotkeys.ts";
import { loadMemory, missMemory } from "./memory.svelte.ts";
import { settingsFile } from "./settings.svelte.ts";
import { forgetThemes, takeTheme } from "./themes/themes.svelte.ts";

type Files = {
  settings?: string | null;
  hotkeys?: string | null;
  state?: string | null;
  /** The texts of the user's themes, by id. */
  themes?: Record<string, string>;
};

/** Starts again from a folder with these files; from an empty one without any. */
export function useFolder({
  settings = null,
  hotkeys = null,
  state = null,
  themes = {},
}: Files = {}): void {
  // First one with a mistake and none, or what was changed before while there was no text would be written now, and a text the page
  // wrote before be taken for that one coming back.
  for (const text of ["{", null, settings]) settingsFile.take(text);
  for (const text of ["{", null, hotkeys]) hotkeysFile.take(text);
  // Nor is what was kept while there was no text to go to this one.
  missMemory();
  loadMemory(state);
  forgetThemes();
  for (const [id, text] of Object.entries(themes)) takeTheme(`themes/${id}.json`, text);
  forgetProblems();
}

/** The text of a theme file with only the colours it must have. */
export function themeFileText(name: string, base = "#101010", more: object = {}): string {
  const colors = {
    "background.base": base,
    "background.panel": "#202020",
    "text.normal": "#eeeeee",
    "accent.normal": "#3399ff",
  };
  return JSON.stringify({ name, type: "dark", colors, ...more });
}
