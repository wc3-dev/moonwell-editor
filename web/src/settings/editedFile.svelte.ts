import { changeFile } from "./folder.ts";
import { lineOfKey, type Problem, parseObject, setKey } from "./jsonc.ts";

type Values = Record<string, unknown>;

/** What was changed on the page, the text it made and the one that it was made from. */
type Change = { changes: Values; text: string; from: string | null };

/**
 * A file that people edit by hand too, as `settings.json` and `hotkeys.json` are (mdlsvensson, 2026-11-02). A change made
 * on the page is edited into the file's latest text, so its comments and order stay. A file that cannot be read is not
 * written to: a person's half-saved edit is never written over, and the page keeps the values it has until a text comes
 * that reads. Of one that another program holds, what was changed on the page meanwhile is written then. Nor is a text written
 * over that another program saved just now and the page has not heard of: the change is made in that one.
 */
export class EditedFile {
  readonly #name: string;
  /** What it holds: what it held last while it cannot be read, with what was changed on the page since. */
  values = $state.raw<Values>({});
  /** Why it cannot be read; null while it can. */
  broken = $state.raw<Problem | null>(null);
  /** The latest text; null while there is no file. */
  #text = $state.raw<string | null>(null);
  // The texts the page wrote and has not heard come back yet, oldest first.
  #ours: string[] = [];
  // The changes that the core has not answered yet, oldest first.
  #sent: Change[] = [];
  // What was changed since the core could not read it, and what could not be written. It is written once a text comes, or with the
  // next change. Null while it can be read and written, or the core knows of a mistake in it.
  #waiting: Values | null = null;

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
      const latest = text === this.#text;
      this.#ours = latest ? [] : this.#ours.slice(echo + 1);
      if (latest && this.#waiting) this.change({});
      return;
    }
    this.#read(text, unreadable);
  }

  #read(text: string | null, unreadable = false): void {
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
  change(changes: Values): void {
    const values = Object.entries({ ...this.values, ...changes });
    this.values = Object.fromEntries(values.filter(([, value]) => value !== undefined));
    if (this.broken) {
      if (this.#waiting) Object.assign(this.#waiting, changes);
      return;
    }
    const all = { ...this.#waiting, ...changes };
    this.#waiting = null;
    const from = this.#text;
    const before = from ?? this.#newText();
    const after = Object.entries(all).reduce(
      (text, [key, value]) => setKey(text, key, value),
      before,
    );
    if (after === before) {
      // The text says so already, but one that the core has yet to answer may not: it is made again when that is refused.
      Object.assign(this.#sent.at(-1)?.changes ?? {}, all);
      return;
    }
    this.#text = after;
    this.#ours.push(after);
    void this.#send({ changes: all, text: after, from });
  }

  async #send(change: Change): Promise<void> {
    this.#sent.push(change);
    const answer = await changeFile(this.#name, change.text, change.from);
    const at = this.#sent.indexOf(change);
    // One that is not there any more waits with the one before it, or was sent again with that.
    if (at < 0) return;
    if (answer === true) {
      this.#sent.splice(at, 1);
      return;
    }
    // Those after it were made from its text, which the file never had.
    const unwritten = this.#sent.splice(at);
    for (const { text } of unwritten) {
      const ours = this.#ours.indexOf(text);
      if (ours >= 0) this.#ours.splice(ours, 1);
    }
    if (this.#text === unwritten.at(-1)?.text) this.#text = change.from;
    this.#waiting = Object.assign({}, ...unwritten.map(({ changes }) => changes), this.#waiting);
    if (answer !== false) this.#read(answer.text);
  }

  /** Where its schema is, for suggestions in the program it is edited in. */
  #newText(): string {
    const schema = this.#name.replace(".json", ".schema.json");
    return `{\n  "$schema": "./schemas/${schema}"\n}\n`;
  }
}
