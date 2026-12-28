import { writeFile } from "./folder.ts";
import { lineOfKey, type Problem, parseObject, setKey } from "./jsonc.ts";

/**
 * A file that people edit by hand too, as `settings.json` and `hotkeys.json` are (mdlsvensson, 2026-11-02). A change made
 * on the page is edited into the file's latest text, so its comments and order stay. A file that cannot be read is not
 * written to: a person's half-saved edit is never written over, and the page keeps the values it has until a text comes
 * that reads. Of one that another program holds, what was changed on the page meanwhile is written then.
 */
export class EditedFile {
  readonly #name: string;
  /** What it holds: what it held last while it cannot be read, with what was changed on the page since. */
  values = $state.raw<Record<string, unknown>>({});
  /** Why it cannot be read; null while it can. */
  broken = $state.raw<Problem | null>(null);
  /** The latest text; null while there is no file. */
  #text = $state.raw<string | null>(null);
  // The texts the page wrote and has not heard come back yet, oldest first.
  #ours: string[] = [];
  // What was changed since the core could not read it; null while it can, or knows of a mistake in it.
  #waiting: Record<string, unknown> | null = null;

  constructor(name: string) {
    this.#name = name;
  }

  /** The line a key is on; undefined for a key that is not there. */
  lineOf(key: string): number | undefined {
    return this.#text === null ? undefined : lineOfKey(this.#text, key);
  }

  /** Takes the text it has now: null when it is not there, `unreadable` when the core could not read it. */
  take(text: string | null, unreadable = false): void {
    const echo = unreadable || text === null ? -1 : this.#ours.indexOf(text);
    if (echo >= 0) {
      // The page's own write came back, however late, or a later one that stands for the writes before it. After the last
      // one nothing is on its way any more, also when the page had written the same text before.
      this.#ours = text === this.#text ? [] : this.#ours.slice(echo + 1);
      return;
    }
    this.#ours = [];
    const { root, problems } = unreadable
      ? { root: {}, problems: [{ code: "unreadable" } as Problem] }
      : parseObject(text);
    this.broken = problems[0] ?? null;
    const waiting = this.#waiting;
    this.#waiting = unreadable ? (waiting ?? {}) : null;
    if (this.broken) return;
    this.#text = text;
    this.values = root;
    if (waiting) this.change(waiting);
  }

  /** Sets keys, and takes those out whose value is undefined. All of them are one write. */
  change(changes: Record<string, unknown>): void {
    const values = Object.entries({ ...this.values, ...changes });
    this.values = Object.fromEntries(values.filter(([, value]) => value !== undefined));
    if (this.#waiting) Object.assign(this.#waiting, changes);
    if (this.broken) return;
    const before = this.#text ?? this.#newText();
    const after = Object.entries(changes).reduce(
      (text, [key, value]) => setKey(text, key, value),
      before,
    );
    if (after === before) return;
    this.#text = after;
    this.#ours.push(after);
    void writeFile(this.#name, after);
  }

  /** Where its schema is, for suggestions in the program it is edited in. */
  #newText(): string {
    const schema = this.#name.replace(".json", ".schema.json");
    return `{\n  "$schema": "./schemas/${schema}"\n}\n`;
  }
}
