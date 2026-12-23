import { SvelteMap } from "svelte/reactivity";
import type { Shell } from "../controls/index.ts";
import { errorText } from "./bridge.ts";
import type { MapInfo } from "./index.ts";

/** An answer, and which state of the map it was asked for: the versions of the parts it comes from. */
type Kept<Answer> = { map: MapInfo; version: string; answer: Answer | null; problem: string };
type Asked = { map: MapInfo; version: string; done: Promise<void> };

// Enough for the lists of every kind and the objects looked at lately.
const most = 32;

/**
 * What the pages show of the open map: the core's answers to one message, by its arguments. An answer is kept until a part
 * of the map it comes from has another version (after an edit, an undo or a redo), and is then asked for again, once
 * something still shows it. The old one shows until the new one is there.
 */
export class FromMap<Args extends object, Answer> {
  readonly #shell: Pick<Shell, "map">;
  readonly #parts: readonly string[];
  readonly #read: (args: Args) => Promise<Answer>;
  readonly #kept = new SvelteMap<string, Kept<Answer>>();
  readonly #asked = new Map<string, Asked>();

  /**
   * @param parts The parts of the map the answers come from, as `MapState.parts` names them.
   * @param read The message, such as `part("objects").tree`.
   */
  constructor(
    shell: Pick<Shell, "map">,
    parts: readonly string[],
    read: (args: Args) => Promise<Answer>,
  ) {
    this.#shell = shell;
    this.#parts = parts;
    this.#read = read;
  }

  /** The answer; null until it is there. A template or `$derived` that reads it follows the map. */
  get(args: Args): Answer | null {
    return this.#find(args)?.answer ?? null;
  }

  /** Why the core refused; "" when it did not. */
  problem(args: Args): string {
    return this.#find(args)?.problem ?? "";
  }

  /** Ends once `get` gives the answer for the map as it is now. */
  async caughtUp(args: Args): Promise<void> {
    this.#find(args);
    await this.#asked.get(JSON.stringify(args))?.done;
  }

  #find(args: Args): Kept<Answer> | undefined {
    const open = this.#shell.map;
    if (!open || !this.#parts.every((part) => part in open.state.parts)) return undefined;
    const { info } = open;
    const version = this.#parts.map((part) => open.state.parts[part]?.version).join();
    const key = JSON.stringify(args);
    const kept = this.#kept.get(key);
    const ofThisMap = kept?.map === info;
    if (!ofThisMap || kept.version !== version) this.#ask(key, args, info, version);
    return ofThisMap ? kept : undefined;
  }

  #ask(key: string, args: Args, map: MapInfo, version: string): void {
    const last = this.#asked.get(key);
    if (last?.map === map && last.version === version) return;
    // Asked a moment later: a `$derived` that reads an answer may not change anything while it does.
    const done = Promise.resolve()
      .then(() => this.#read(args))
      .then(
        (answer) => this.#keep(key, { map, version, answer, problem: "" }),
        (error) => this.#keep(key, { map, version, answer: null, problem: errorText(error) }),
      );
    this.#asked.set(key, { map, version, done });
  }

  #keep(key: string, kept: Kept<Answer>): void {
    this.#kept.delete(key);
    this.#kept.set(key, kept);
    for (const oldest of this.#kept.keys()) {
      if (this.#kept.size <= most) break;
      this.#kept.delete(oldest);
      this.#asked.delete(oldest);
    }
  }
}
