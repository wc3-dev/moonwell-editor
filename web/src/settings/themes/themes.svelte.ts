/**
 * The themes to choose from (mdlsvensson, 2026-11-02): the editor's own, and the user's, which are the `.json` files in
 * `.moonwell\themes\`. One of the user's with the id of one of the editor's is used in its place. A theme file that is
 * saved and cannot be read, such as a half-written one, keeps the last version that could.
 */
import { showFolder, writeFile } from "../folder.ts";
import type { Problem } from "../jsonc.ts";
import { settings } from "../settings.svelte.ts";
import { parseTheme, type Theme, themeText } from "./format.ts";
import { defaultTheme, shippedThemes } from "./shipped.ts";

/** One of the user's theme files. */
export type ThemeFile = {
  /** Its place in the folder, `themes/<name>.json`. */
  file: string;
  /** The theme's id: the file's name without `.json`. */
  id: string;
  /** The text read last; null for a file the core could not read. */
  text: string | null;
  /** The last version that could be read; null for none. */
  theme: Theme | null;
  /** True when the text is no theme. */
  refused: boolean;
  /** Why it is none, or what is wrong with it. */
  problems: Problem[];
};

let files = $state.raw<ThemeFile[]>([]);

/** The user's theme files, by id. */
export function themeFiles(): ThemeFile[] {
  return files;
}

// Windows tells no file from another by the case of its name, so neither is a theme, whose id is one.
const plain = (id: string) => id.toLowerCase();

/** Whether two ids are of one theme. */
export const isSameId = (one: string, other: string): boolean => plain(one) === plain(other);

const shippedIds = new Set(shippedThemes.map(({ id }) => plain(id)));

/** Whether a file's theme is in use in place of the editor's own. */
export const replacesShipped = ({ theme, id }: ThemeFile) =>
  theme !== null && shippedIds.has(plain(id));

/** The theme id of a place in the folder; undefined for a place that is no theme's. */
const idOf = (file: string) => /^themes\/([^/\\]+)\.json$/i.exec(file)?.[1];

const same = (file: string) => (each: ThemeFile) => plain(each.file) === plain(file);

/** Takes a theme file as it is now: null when it is gone, `unreadable` when the core could not read it. */
export function takeTheme(file: string, text: string | null, unreadable = false): void {
  const id = idOf(file);
  if (id === undefined) return;
  const before = files.find(same(file));
  // What the page wrote itself comes back with the same text. No text is not one: a file that could not be read has none
  // either, and may be gone now.
  if (before?.file === file && text !== null && before.text === text) return;
  const others = files.filter((each) => each !== before);
  const last = before?.theme ?? null;
  if (text !== null || unreadable) others.push(read(file, id, text, last));
  files = others.sort((a, b) => a.id.localeCompare(b.id));
}

function read(file: string, id: string, text: string | null, last: Theme | null): ThemeFile {
  if (text === null) {
    return { file, id, text, theme: last, refused: true, problems: [{ code: "unreadable" }] };
  }
  const { theme, problems } = parseTheme(id, text, "user");
  return { file, id, text, theme: theme ?? last, refused: theme === null, problems };
}

/** Forgets the user's themes, for the tests. */
export function forgetThemes(): void {
  files = [];
}

const all = $derived.by(() => {
  const own = new Map(files.flatMap(({ id, theme }) => (theme ? [[plain(id), theme]] : [])));
  return [
    ...shippedThemes.map((theme) => own.get(plain(theme.id)) ?? theme),
    ...[...own.values()].filter(({ id }) => !shippedIds.has(plain(id))),
  ];
});

/** Every theme: the editor's own, one of the user's in the place of each with its id, then the user's other ones. */
export function allThemes(): Theme[] {
  return all;
}

// The ids of two themes from before the themes had files, which a `settings.json` can still have.
const earlierIds: Record<string, string> = {
  "gruvbox-dark": "gruvbox-dark-medium",
  "one-dark": "one-dark-pro",
};

/** The theme with an id; undefined for none. */
export function themeWith(id: string): Theme | undefined {
  const earlier = earlierIds[plain(id)] ?? "";
  return (
    all.find((theme) => isSameId(theme.id, id)) ?? all.find((theme) => isSameId(theme.id, earlier))
  );
}

/** The theme the page is in: the one chosen, or the default one while there is none with its id. */
export function currentTheme(): Theme {
  return themeWith(settings.theme) ?? (themeWith(defaultTheme) as Theme);
}

// The copies being written, so that asking twice makes two.
const copying = new Set<string>();

/** A name the folder takes (`settingsRules.writable`). */
const fileName = (id: string) =>
  id.replace(/[^A-Za-z0-9 ._-]/g, "-").replace(/^[^A-Za-z0-9]+/, "") || "theme";

/**
 * Writes a theme, with every colour, as a new file of the user's, chooses it and opens the file. The first copy is
 * `<id>-copy.json`, named `<name> (copy)`, the next `<id>-copy-2.json` and `<name> (copy 2)`.
 */
export async function copyTheme({ id: from, name, type, colors }: Theme): Promise<void> {
  const taken = new Set([...files.map(({ id }) => id), ...shippedIds, ...copying].map(plain));
  const first = `${fileName(from)}-copy`;
  let id = first;
  let number = 1;
  while (taken.has(plain(id))) id = `${first}-${++number}`;

  const file = `themes/${id}.json`;
  const text = themeText({ name: `${name} (copy${number > 1 ? ` ${number}` : ""})`, type, colors });
  copying.add(id);
  const written = await writeFile(file, text);
  copying.delete(id);
  if (!written) return;
  takeTheme(file, text);
  settings.theme = id;
  await showFolder(file);
}
