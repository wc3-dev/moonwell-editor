import { untrack } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import { lastSent } from "../bridge/index.ts";
import type { Shell } from "../controls/index.ts";

/**
 * What was typed last in each script, by its id, wherever it was typed: an answer of the core's that was asked for before it was sent
 * has an older text.
 */
export class SentTexts<Id> {
  readonly #shell: Pick<Shell, "map">;
  // `map` is the number of the map it is in, and `message` that which it was sent by.
  readonly #sent = new SvelteMap<Id, { text: string; map: number | undefined; message: number }>();

  constructor(shell: Pick<Shell, "map">) {
    this.#shell = shell;
  }

  /** Keeps a text that the page has just sent. */
  keep(id: Id, text: string): void {
    // It is sent also while Svelte takes the page away, where a plain write would throw.
    untrack(() => this.#sent.set(id, { text, map: this.#shell.map?.id, message: lastSent() }));
  }

  /**
   * The text of a script as the user left it.
   * @param text What the map had when the core was last asked.
   * @param isAfter Whether that was after a message of the page's (`FromMap.isAfter`).
   */
  newest(id: Id, text: string, isAfter: (message: number) => boolean): string;
  newest(id: Id, text: string | null, isAfter: (message: number) => boolean): string | null;
  newest(id: Id, text: string | null, isAfter: (message: number) => boolean): string | null {
    const sent = this.#sent.get(id);
    const isNewer = sent && sent.map === this.#shell.map?.id && !isAfter(sent.message);
    return isNewer ? sent.text : text;
  }

  forget(id: Id): void {
    this.#sent.delete(id);
  }

  clear(): void {
    this.#sent.clear();
  }
}
