import { type CodeTheme, loadCodeThemes } from "../../settings/index.ts";

/** What VS Code has for the colours that a theme's file leaves out. In one of high contrast it also colours selected text. */
const kinds = {
  usual: { dark: "vs-dark", light: "vs" },
  highContrast: { dark: "hc-black", light: "hc-light" },
} as const;

/** What Monaco calls a code theme. */
export const themeName = ({ id }: CodeTheme) => `moonwell-${id}`;

/** The code themes, as an extension gives them to VS Code (mdlsvensson, 2026-11-01): what it adds, and the files they are in. */
export async function themeExtension() {
  const themes = await loadCodeThemes();
  return {
    contributes: themes.map((theme) => ({
      id: themeName(theme),
      label: theme.name,
      uiTheme: kinds[theme.highContrast ? "highContrast" : "usual"][theme.type],
      path: `./${themeName(theme)}.json`,
    })),
    files: new Map(themes.map((theme) => [`/${themeName(theme)}.json`, theme.file])),
  };
}
