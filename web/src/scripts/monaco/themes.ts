import { type CodeTheme, loadCodeThemes } from "../../settings/index.ts";

/** What Monaco calls a code theme. */
export const themeName = ({ id }: CodeTheme) => `moonwell-${id}`;

/** The code themes, as an extension gives them to VS Code (mdlsvensson, 2026-11-01): what it adds, and the files they are in. */
export async function themeExtension() {
  const themes = await loadCodeThemes();
  return {
    contributes: themes.map((theme) => ({
      id: themeName(theme),
      label: theme.name,
      uiTheme: theme.type === "dark" ? ("vs-dark" as const) : ("vs" as const),
      path: `./${themeName(theme)}.json`,
    })),
    files: new Map(themes.map((theme) => [`/${themeName(theme)}.json`, theme.file])),
  };
}
