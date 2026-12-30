/**
 * The `.moonwell` folder in the user's home folder, which has the settings, the hotkeys, the user's themes and what the
 * editor remembers (mdlsvensson, 2026-11-02). The core reads and writes the files. A message about them that fails is a
 * notice in the settings and nothing more: the page goes on with what it has.
 */
import { SvelteMap } from "svelte/reactivity";
import { errorText, type FileText, part } from "../bridge/index.ts";
import { t } from "../controls/index.ts";

const messages = part("settings");

// The failures not put right yet, by what failed; the latest last.
const failures = new SvelteMap<string, string>();

/** What could not be saved or opened last and has not worked since; "" for nothing. */
export function folderProblem(): string {
  return [...failures.values()].at(-1) ?? "";
}

/** Forgets every failure, for the tests. */
export function forgetProblems(): void {
  failures.clear();
}

/** Does `act`, and gives whether it went through. */
async function tried(
  what: string,
  act: () => Promise<unknown>,
  problem: (error: string) => string,
): Promise<boolean> {
  try {
    await act();
    failures.delete(what);
    return true;
  } catch (error) {
    failures.delete(what);
    failures.set(what, problem(errorText(error)));
    return false;
  }
}

const notSaved = (error: string) => t("folder.notSaved", { error });

/** Writes a file: `settings.json`, `hotkeys.json`, `themes/<name>.json` or `schemas/<name>.schema.json`. */
export function writeFile(file: string, text: string): Promise<boolean> {
  return tried(`write ${file}`, () => messages.write({ file, text }), notSaved);
}

/**
 * Writes a file that people edit too, unless it has another text by now than `from`, which the new one was made from (null for no
 * file). Gives what it has then, else whether it was written.
 */
export async function changeFile(
  file: string,
  text: string,
  from: string | null,
): Promise<boolean | FileText> {
  let other: FileText | null = null;
  const written = await tried(
    `write ${file}`,
    async () => {
      other = await messages.write({ file, text, from: { text: from } });
    },
    notSaved,
  );
  return other ?? written;
}

/** Where a value is in `state.json`: its key, and the keys to it within the value of that one. */
export type Place = readonly [key: string, ...within: string[]];

/** What becomes of a list of texts: one goes, and another comes in its place, or at the end when none goes. */
export type ListChange = { remove?: string | undefined; add?: string | undefined };

const inState = ([key, ...within]: Place) => (within.length > 0 ? { key, within } : { key });

/** Keeps one value of `state.json`. */
export function keepValue(place: Place, value: unknown): Promise<boolean> {
  return tried("write state.json", () => messages.keep({ ...inState(place), value }), notSaved);
}

/** Changes a list in `state.json`. */
export function keepInList(place: Place, change: ListChange): Promise<boolean> {
  return tried(
    "write state.json",
    () => messages.keepInList({ ...inState(place), ...change }),
    notSaved,
  );
}

/** Opens a file, `themes`, or without a place the folder itself, in the program the computer has for it. */
export function showFolder(place: string | null = null): Promise<boolean> {
  const where = place === null ? ".moonwell" : `.moonwell/${place}`;
  return tried(
    `open ${where}`,
    () => messages.show({ place }),
    (error) => t("folder.notOpened", { where, error }),
  );
}

const schemas = import.meta.glob<string>("./schemas/*.json", {
  query: "?raw",
  import: "default",
  eager: true,
});

/** Writes the schemas of the files into the folder, so they match this version. */
export function writeSchemas(): void {
  for (const [path, text] of Object.entries(schemas)) {
    void writeFile(path.slice("./".length), text);
  }
}
