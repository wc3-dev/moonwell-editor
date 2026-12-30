import { settings } from "../settings.svelte.ts";
import { currentTheme } from "../themes/themes.svelte.ts";
import { type CodeTheme, codeColors, codeThemeWith, loadCodeTheme } from "./codeThemes.ts";

/**
 * The theme scripts are drawn in: the one chosen for them (mdlsvensson, 2026-10-31), else Dark Plus, or Light Plus under a
 * light editor theme (mdlsvensson, 2026-11-02).
 */
export function currentCodeTheme(): CodeTheme {
  const usual = currentTheme().type === "light" ? "light-plus" : "dark-plus";
  return codeThemeWith(settings.codeTheme ?? usual) as CodeTheme;
}

/**
 * Puts the background of a code theme on the page once it is loaded, as `--code-bg`: it is behind a script until Monaco has started,
 * which knows the theme itself. Returns the function that no longer has it done.
 */
export function putOnCode(theme: CodeTheme): () => void {
  let wanted = true;
  void loadCodeTheme(theme).then((loaded) => {
    if (wanted) document.documentElement.style.setProperty("--code-bg", codeColors(loaded).bg);
  });
  return () => {
    wanted = false;
  };
}
