/**
 * The code themes: VS Code's own theme files as their authors publish them, from Shiki's collection (tm-themes), so a
 * script looks as it does in VS Code (mdlsvensson, 2026-11-01). Monaco reads the files as they are. A script box on a card
 * has one colour per kind of word, read from the same file. Aurora X is left out, for its GPL. The files, 2 MB in all, load
 * when a theme is first wanted; tm-themes' own index names them.
 */
import { themes } from "tm-themes";
import { scopeColor, type TokenRule } from "./scopeColor.ts";

const files = import.meta.glob<string>(
  ["/node_modules/tm-themes/themes/*.json", "!/node_modules/tm-themes/themes/aurora-x.json"],
  { query: "?raw", import: "default" },
);

const fileOf = (id: string) => `/node_modules/tm-themes/themes/${id}.json`;

/** A code theme's name and kind; `loadCodeTheme` gives its colours. */
export type CodeTheme = {
  id: string;
  name: string;
  type: "dark" | "light";
  /**
   * Whether it is one of VS Code's kind for high contrast, in which selected text has a colour of its own. Its file does not say so:
   * the extension that it is from does.
   */
  highContrast: boolean;
};

/** A code theme with what is in its file. */
export type LoadedCodeTheme = CodeTheme & {
  /** The colours of the editor around the text, by VS Code's names. */
  colors: Record<string, string>;
  tokenColors: TokenRule[];
  /** The file's text, for Monaco. */
  file: string;
};

/** Every code theme, the dark ones first, as the page is dark. */
export const codeThemes: readonly CodeTheme[] = themes
  .filter(({ name }) => fileOf(name) in files)
  .map(({ name, displayName, type }) => ({
    id: name,
    name: displayName,
    type,
    highContrast: name.endsWith("-high-contrast"),
  }))
  .sort((a, b) => a.type.localeCompare(b.type) || a.name.localeCompare(b.name));

// The ids of two themes from before scripts had VS Code's, which a `settings.json` can still have.
const earlierIds: Record<string, string> = {
  "gruvbox-dark": "gruvbox-dark-medium",
  "one-dark": "one-dark-pro",
};

/** The code theme with an id; undefined for none. */
export function codeThemeWith(id: string): CodeTheme | undefined {
  return codeThemes.find((theme) => theme.id === (earlierIds[id] ?? id));
}

const loaded = new Map<string, Promise<LoadedCodeTheme>>();

/** A code theme with its colours, loaded once. */
export function loadCodeTheme(theme: CodeTheme): Promise<LoadedCodeTheme> {
  const before = loaded.get(theme.id);
  if (before) return before;
  const load = files[fileOf(theme.id)] as () => Promise<string>;
  const loading = load().then((file) => {
    const { colors, tokenColors } = JSON.parse(file);
    return { ...theme, colors, tokenColors, file };
  });
  loaded.set(theme.id, loading);
  return loading;
}

/** Every code theme with its colours, in the order of `codeThemes`. */
export function loadCodeThemes(): Promise<LoadedCodeTheme[]> {
  return Promise.all(codeThemes.map(loadCodeTheme));
}

/** What the colours of a script are for. The page has each as a CSS variable, `--code-keyword`. */
export const codeTokens = [
  "bg",
  "fg",
  "gutter",
  "selection",
  "selected",
  "keyword",
  "type",
  "string",
  "number",
  "comment",
  "function",
  "special",
  "operator",
] as const;

export type CodeToken = (typeof codeTokens)[number];

/**
 * A theme's colours for a script box. What a file leaves out is VS Code's default for its kind of theme. Selected text keeps the
 * colour of each word but in a theme of high contrast.
 */
export function codeColors(theme: LoadedCodeTheme): Record<CodeToken, string> {
  const { colors, tokenColors } = theme;
  const dark = theme.type === "dark";
  const fg = colors["editor.foreground"] ?? (dark ? "#d4d4d4" : "#000000");
  const of = (scope: string) => scopeColor(tokenColors, scope, fg);
  return {
    bg: colors["editor.background"] ?? (dark ? "#1e1e1e" : "#ffffff"),
    fg,
    gutter: colors["editorLineNumber.foreground"] ?? (dark ? "#858585" : "#237893"),
    selection: colors["editor.selectionBackground"] ?? (dark ? "#264f78" : "#add6ff"),
    selected: (theme.highContrast && colors["editor.selectionForeground"]) || "currentcolor",
    keyword: of("keyword.control"),
    type: of("support.type"),
    string: of("string.quoted.double"),
    number: of("constant.numeric"),
    comment: of("comment.line"),
    function: of("entity.name.function"),
    special: of("variable.other.constant"),
    operator: of("keyword.operator"),
  };
}
