/**
 * The `.moonwell` folder in the user's home folder, which has the settings, the hotkeys, the user's themes and what the
 * editor remembers (mdlsvensson, 2026-11-02). The core reads and writes the files. A message about them that fails is a
 * notice in the settings and nothing more: the page goes on with what it has.
 */
import { SvelteMap } from "svelte/reactivity";
import { errorText, part } from "../bridge/index.ts";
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

/** Keeps one value of `state.json`. */
export function keepValue(key: string, value: unknown): Promise<boolean> {
  return tried("write state.json", () => messages.keep({ key, value }), notSaved);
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
