/**
 * The editor's theme files (mdlsvensson, 2026-11-02): one JSON file per theme, whose `colors` set any of the colours below and
 * leave the rest to be worked out. The keys are a public format: they are never renamed or removed.
 */
import { isRecord, lineOfKey, type Problem, parseJsonc } from "../jsonc.ts";
import { flattened, isHexColor } from "./color.ts";
import { fillColors } from "./fill.ts";

// biome-ignore format: one group to a line
export const colorKeys = [
  "background.base", "background.panel", "background.gutter", "background.raised", "background.hover",
  "background.field", "background.selection", "background.button",
  "border.normal", "border.faint",
  "text.normal", "text.soft", "text.muted", "text.faint",
  "accent.normal", "accent.text", "accent.background",
  "state.changed", "state.warning", "state.warningBackground",
  "kind.unit", "kind.item", "kind.destructable", "kind.doodad", "kind.ability", "kind.buff", "kind.upgrade",
  "terminal.background", "terminal.foreground", "terminal.cursor", "terminal.selection",
  "terminal.black", "terminal.red", "terminal.green", "terminal.yellow",
  "terminal.blue", "terminal.magenta", "terminal.cyan", "terminal.white",
  "terminal.brightBlack", "terminal.brightRed", "terminal.brightGreen", "terminal.brightYellow",
  "terminal.brightBlue", "terminal.brightMagenta", "terminal.brightCyan", "terminal.brightWhite",
] as const;

export type ColorKey = (typeof colorKeys)[number];

/** The colours every theme sets, which the rest are worked out from. */
export const requiredKeys: readonly ColorKey[] = [
  "background.base",
  "background.panel",
  "text.normal",
  "accent.normal",
];

export type ThemeType = "dark" | "light";

export type Colors = Record<ColorKey, string>;

export type Theme = {
  /** The file's name without `.json`. */
  id: string;
  name: string;
  type: ThemeType;
  /** Every colour, each a solid `#rrggbb`. */
  colors: Colors;
  source: "shipped" | "user";
  /** What is wrong with the file without stopping it from loading. */
  problems: Problem[];
};

const known = new Set<string>(colorKeys);
const topKeys = new Set(["$schema", "name", "type", "colors"]);

/**
 * A theme from the text of its file. A file that can't be read, has no name or type, or lacks a required colour gives
 * no theme; any other mistake is a problem and that key is worked out instead.
 */
export function parseTheme(
  id: string,
  text: string,
  source: Theme["source"],
): { theme: Theme | null; problems: Problem[] } {
  const { value, problems } = parseJsonc(text);
  if (problems.length > 0) return { theme: null, problems };

  const file = isRecord(value) ? value : {};
  const at: LineOf = (key, ...within) => {
    const line = lineOfKey(text, key, within);
    return line === undefined ? {} : { line };
  };
  const name = typeof file.name === "string" && file.name.trim() !== "" ? file.name : undefined;
  const type = file.type === "dark" || file.type === "light" ? file.type : undefined;
  if (name === undefined) problems.push({ code: "noName", ...at("name") });
  if (type === undefined) problems.push({ code: "badType", ...at("type") });
  for (const key of Object.keys(file)) {
    if (!topKeys.has(key)) problems.push({ code: "unknownKey", key, ...at(key) });
  }
  const given = readColors(file.colors, at);
  problems.push(...given.problems);
  if (name === undefined || type === undefined || !given.whole) return { theme: null, problems };

  const colors = fillColors(type, solid(type, given.colors));
  return { theme: { id, name, type, colors, source, problems }, problems };
}

/** Says at which line of a theme's text a key is, in the objects it is in. */
type LineOf = (key: string, ...within: string[]) => { line?: number };

/** The colours that a theme's file sets, whether all that it has to are among them, and what is wrong with the others. */
function readColors(
  file: unknown,
  at: LineOf,
): { colors: Partial<Colors>; whole: boolean; problems: Problem[] } {
  const colors: Partial<Colors> = {};
  const problems: Problem[] = [];
  const bad = new Set<string>();
  for (const [key, color] of Object.entries(isRecord(file) ? file : {})) {
    if (!known.has(key)) problems.push({ code: "unknownKey", key, ...at(key, "colors") });
    else if (typeof color === "string" && isHexColor(color)) colors[key as ColorKey] = color;
    else {
      const required = requiredKeys.some((each) => each === key);
      const code = required ? "badRequiredColor" : "badColor";
      problems.push({ code, key, ...at(key, "colors") });
      bad.add(key);
    }
  }
  const lacking = requiredKeys.filter((key) => colors[key] === undefined);
  for (const key of lacking) if (!bad.has(key)) problems.push({ code: "missing", key });
  return { colors, whole: lacking.length === 0, problems };
}

/** A theme's own colours, none see-through: laid over the panel, the panel over the base, and the base over black or white. */
function solid(type: ThemeType, given: Partial<Colors>): Partial<Colors> {
  const base = flattened(
    given["background.base"] as string,
    type === "dark" ? "#000000" : "#ffffff",
  );
  const panel = flattened(given["background.panel"] as string, base);
  const set: Partial<Colors> = {};
  for (const key of colorKeys) {
    const color = given[key];
    if (color !== undefined) set[key] = flattened(color, panel);
  }
  return { ...set, "background.base": base, "background.panel": panel };
}

/** The text of a theme file with every colour written, 2-space indented. */
export function themeText(theme: Pick<Theme, "name" | "type" | "colors">): string {
  const colors = Object.fromEntries(colorKeys.map((key) => [key, theme.colors[key]]));
  const file = {
    $schema: "../schemas/theme.schema.json",
    name: theme.name,
    type: theme.type,
    colors,
  };
  return `${JSON.stringify(file, null, 2)}\n`;
}
