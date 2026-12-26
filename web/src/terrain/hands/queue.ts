import { typing } from "../../controls/index.ts";

/**
 * Sends what a drag gathers, one step at a time: what comes meanwhile goes together in the next. Once the core has refused a
 * step, nothing more goes.
 */
export class Queue<Item> {
  readonly #send: (items: Item[]) => Promise<unknown>;
  readonly #refused: () => void;
  #gathered: Item[] = [];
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

  /** Ends once all that was gathered is sent. */
  async done(): Promise<void> {
    await this.#sending;
  }

  async #go(): Promise<void> {
    // A save that is asked for meanwhile comes after what is gathered.
    const settled = typing(() => void this.#step());
    while (this.#gathered.length > 0) {
      if ((await this.#step()) !== undefined) continue;
      this.#stopped = true;
      this.#gathered = [];
      this.#refused();
    }
    settled();
    this.#sending = null;
  }

  #step(): Promise<unknown> {
    const items = this.#gathered;
    this.#gathered = [];
    return items.length > 0 ? this.#send(items) : Promise.resolve(null);
  }
}
