import { SvelteMap } from "svelte/reactivity";
import type { Shell } from "../controls/index.ts";
import { errorText, lastSent } from "./bridge.ts";
import type { MapInfo } from "./index.ts";
import { keepSame } from "./keepSame.ts";

/**
 * Which state of the map something was asked for: the versions of the parts it comes from. The last question has the highest number.
 * `after` is the message that the page sent last before it (`lastSent`).
 */
type Question = { map: MapInfo; version: string; number: number; after: number };
/** An answer, and what it was asked for. */
type Kept<Answer> = Question & { answer: Answer | null; problem: string };
type Asked = Question & { done: Promise<void> };

// Enough for the lists of every kind and the objects looked at lately.
const most = 32;

/**
 * What the pages show of the open map: the core's answers to one message, by its arguments. An answer is kept until a part
 * of the map it comes from has another version (after an edit, an undo or a redo), and is then asked for again, once
 * something still shows it. The old one shows until the new one is there.
 */
export class FromMap<Args extends object, Answer> {
  readonly #shell: Pick<Shell, "map">;
  readonly #from: readonly string[] | (() => unknown);
  readonly #read: (args: Args) => Promise<Answer>;
  readonly #kept = new SvelteMap<string, Kept<Answer>>();
  /** The version of each: another one that comes with the same answer matters only to what reads this (`now`). */
  readonly #versions = new SvelteMap<string, string>();
  readonly #asked = new Map<string, Asked>();
  /** When each was last looked at, as a number that goes up. A `$derived` that looks may change nothing that others follow. */
  readonly #looked = new Map<string, number>();
  #count = 0;
  #looks = 0;

  /**
   * @param from The parts of the map the answers come from, as `MapState.parts` names them; none for what stays the same
   * while a map is open. Or a function that gives another value each time they are to be asked for again.
   * @param read The message, such as `part("objects").tree`.
   */
  constructor(
    shell: Pick<Shell, "map">,
    from: readonly string[] | (() => unknown),
    read: (args: Args) => Promise<Answer>,
  ) {
    this.#shell = shell;
    this.#from = from;
    this.#read = read;
  }

  /** The answer; null until it is there. A template or `$derived` that reads it follows the map. */
  get(args: Args): Answer | null {
    return this.#find(args)?.answer ?? null;
  }

  /** The answer for the map as it is now; null while that one is not there. */
  now(args: Args): Answer | null {
    const kept = this.#find(args);
    const version = this.#versions.get(this.#key(args));
    return kept && version === this.#open()?.version ? kept.answer : null;
  }

  /** Whether the answer was asked for after the page had sent a message, so that it knows of what that did. */
  isAfter(args: Args, message: number): boolean {
    const kept = this.#find(args);
    // All that changes when a later answer is the same as the one before.
    this.#versions.get(this.#key(args));
    return kept !== undefined && kept.after >= message;
  }

  /** Lets go of an answer: what it was about is gone, and something else will go by the same arguments. */
  forget(args: Args): void {
    this.#forget(this.#key(args));
  }

  /** Why the core refused; "" when it did not. */
  problem(args: Args): string {
    return this.#find(args)?.problem ?? "";
  }

  /** Ends once `get` gives the answer for the map as it is now. */
  async caughtUp(args: Args): Promise<void> {
    this.#find(args);
    await this.#asked.get(this.#key(args))?.done;
  }

  /** What an answer is kept by. Those of a map stay while the campaign that is open beside it shows. */
  #key(args: Args): string {
    return `${this.#shell.map?.id} ${JSON.stringify(args)}`;
  }

  /** The open map, and the version of what the answers come from; undefined while there is nothing to ask of. */
  #open(): { info: MapInfo; version: string } | undefined {
    const open = this.#shell.map;
    if (!open) return undefined;
    const { info } = open;
    const { parts } = open.state;
    const from = this.#from;
    if (typeof from === "function") return { info, version: `${from()}` };
    if (!from.every((part) => part in parts)) return undefined;
    return { info, version: from.map((part) => parts[part]?.version).join() };
  }

  #find(args: Args): Kept<Answer> | undefined {
    const open = this.#open();
    if (!open) return undefined;
    const { info, version } = open;
    const key = this.#key(args);
    this.#looked.set(key, ++this.#looks);
    const kept = this.#kept.get(key);
    const ofThisMap = kept?.map === info;
    if (!ofThisMap || kept.version !== version) this.#ask(key, args, info, version);
    return ofThisMap ? kept : undefined;
  }

  #ask(key: string, args: Args, map: MapInfo, version: string): void {
    const last = this.#asked.get(key);
    if (last?.map === map && last.version === version) return;
    const question = { map, version, number: ++this.#count, after: 0 };
    // Asked a moment later: a `$derived` that reads an answer may not change anything while it does.
    const done = Promise.resolve()
      .then(() => {
        question.after = lastSent();
        return this.#read(args);
      })
      .then(
        (answer) => this.#keep(key, { ...question, answer, problem: "" }),
        (error) => this.#keep(key, { ...question, answer: null, problem: errorText(error) }),
      );
    this.#asked.set(key, { ...question, done });
  }

  #keep(key: string, kept: Kept<Answer>): void {
    const old = this.#kept.get(key);
    // It can come after the answer to a later question.
    if (old && old.number > kept.number) return;
    this.#versions.set(key, kept.version);
    if (old && old.map === kept.map && kept.answer !== null) {
      kept.answer = keepSame(old.answer, kept.answer);
      if (kept.answer === old.answer) {
        // What shows it has nothing to draw anew.
        old.version = kept.version;
        old.number = kept.number;
        old.after = kept.after;
        return;
      }
    }
    this.#kept.set(key, kept);
    if (this.#kept.size > most) this.#forgetOldest();
  }

  /** Lets go of the answer that nobody has looked at for the longest time. */
  #forgetOldest(): void {
    const looked = (key: string) => this.#looked.get(key) ?? 0;
    const oldest = [...this.#kept.keys()].reduce((one, other) =>
      looked(other) < looked(one) ? other : one,
    );
    if (oldest !== undefined) this.#forget(oldest);
  }

  #forget(key: string): void {
    for (const all of [this.#kept, this.#versions, this.#asked, this.#looked]) all.delete(key);
  }
}
