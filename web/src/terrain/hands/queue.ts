import { typing } from "../../controls/index.ts";

/**
 * Sends what a drag gathers, one step at a time: what comes meanwhile goes together in the next. Once the core has refused a
 * step, nothing more goes. A save that is asked for meanwhile comes after what is gathered, so that goes at once then, while the
 * step before is still under way.
 */
export class Queue<Item> {
  readonly #send: (items: Item[]) => Promise<unknown>;
  readonly #refused: () => void;
  #gathered: Item[] = [];
  /** The answers that are still to come, in the order they were asked for. */
  #underWay: Promise<unknown>[] = [];
  #sending: Promise<void> | null = null;
  #stopped = false;

  /**
   * @param send Sends some of it; gives nothing when the core refused.
   * @param refused Is told of that.
   */
  constructor(send: (items: Item[]) => Promise<unknown>, refused: () => void = () => {}) {
    this.#send = send;
    this.#refused = refused;
  }

  add(...items: Item[]): void {
    if (this.#stopped || items.length === 0) return;
    this.#gathered.push(...items);
    this.#sending ??= this.#go();
  }

  /** Ends once the core has answered all that was gathered. */
  async done(): Promise<void> {
    await this.#sending;
  }

  async #go(): Promise<void> {
    const settled = typing(() => this.#step());
    for (;;) {
      if (this.#underWay.length === 0) this.#step();
      const answer = this.#underWay.shift();
      if (!answer) break;
      if ((await answer) !== undefined || this.#stopped) continue;
      this.#stopped = true;
      this.#gathered = [];
      this.#refused();
    }
    settled();
    this.#sending = null;
  }

  #step(): void {
    const items = this.#gathered;
    this.#gathered = [];
    if (items.length > 0) this.#underWay.push(this.#send(items));
  }
}
