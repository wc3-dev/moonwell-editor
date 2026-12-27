import type { ClipView } from "../bridge/index.ts";

/** What was copied, while it is being pasted: it follows the mouse until a click puts it down. */
export class Clip {
  /** What follows the mouse; null when nothing does. */
  pasted = $state.raw<ClipView | null>(null);
  /** The question for it that the core has yet to answer; null for none. */
  #asked: object | null = null;

  get pasting(): boolean {
    return this.pasted !== null;
  }

  /** Whether something is asked for that is to be pasted. */
  get isAsked(): boolean {
    return this.#asked !== null;
  }

  /** What the core answers of it; undefined once pasting was stopped, or something else asked, meanwhile. */
  async ask<Answer>(question: () => Promise<Answer>): Promise<Answer | undefined> {
    const asked = {};
    this.#asked = asked;
    const answer = await question();
    if (this.#asked !== asked) return undefined;
    this.#asked = null;
    return answer;
  }

  stop(): void {
    this.pasted = null;
    this.#asked = null;
  }
}
