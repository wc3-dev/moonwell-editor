/**
 * What the editor remembers by itself, in `state.json` (mdlsvensson, 2026-11-02). The file is the editor's and not the
 * user's, so a value goes to the core as it changes, and the page never edits the text. Another window of the editor changes
 * the file too, and this one does not hear of it. So of a value with much in it only what changed is sent. The recent maps are in it
 * too, but those the core keeps.
 */
import { keepInList, keepValue, type ListChange, type Place } from "./folder.ts";
import { parseObject } from "./jsonc.ts";

export type { ListChange } from "./folder.ts";

let memory = $state.raw<Record<string, unknown>>({});
/** What was kept since the core could not read the file, to be done again once it can; null while there is no need to. */
let waiting: (() => void)[] | null = null;

/** Takes the text of `state.json`: null when it is not there. One with a mistake holds nothing. */
export function loadMemory(text: string | null): void {
  memory = parseObject(text).root;
  const again = waiting ?? [];
  waiting = null;
  for (const keep of again) keep();
}

/** The core could not read `state.json`: nothing goes there until its text comes, as nobody knows what is in it. */
export function missMemory(): void {
  memory = {};
  waiting = [];
}

/** What was kept by the name `key`; undefined for nothing. */
export function remembered(key: string): unknown {
  return memory[key];
}

/** Keeps a value for the next start: that of a key, or one within it, beside what else is there. */
export function remember(place: string | Place, value: unknown): void {
  const at: Place = typeof place === "string" ? [place] : place;
  memory = changed(memory, at, () => value);
  if (waiting) waiting.push(() => remember(at, value));
  else void keepValue(at, value);
}

/** Takes a text out of a list that is kept, and puts another in its place, or at the end when it takes out none. */
export function rememberInList(place: Place, change: ListChange): void {
  memory = changed(memory, place, (list) => listed(list, change));
  if (waiting) waiting.push(() => rememberInList(place, change));
  else void keepInList(place, change);
}

/** An object with the value at a place in it changed. What is no object on the way becomes one. */
function changed(
  from: unknown,
  [key, ...within]: readonly string[],
  change: (value: unknown) => unknown,
): Record<string, unknown> {
  const all = typeof from === "object" && !Array.isArray(from) ? { ...from } : {};
  const { [key as string]: value } = all as Record<string, unknown>;
  return {
    ...all,
    [key as string]: within.length > 0 ? changed(value, within, change) : change(value),
  };
}

/** As the core changes it (EditorState.cs). */
function listed(list: unknown, { remove, add }: ListChange): unknown[] {
  const items: unknown[] = Array.isArray(list) ? list : [];
  const at = remove === undefined ? -1 : items.indexOf(remove);
  const left = at < 0 ? items : items.toSpliced(at, 1);
  if (add === undefined || left.includes(add)) return left;
  return left.toSpliced(at < 0 ? left.length : at, 0, add);
}
