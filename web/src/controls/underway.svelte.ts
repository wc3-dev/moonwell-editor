/**
 * The values that a control has sent and the page does not have yet. What the control shows is older than they are until then, so
 * what the user sets next goes by the last of them: to set the value back that shows is a change as well.
 */
export class Underway<Value> {
  #values = $state.raw<{ value: Value }[]>([]);

  /** Whether there are any. */
  get any(): boolean {
    return this.#values.length > 0;
  }

  /** The one sent last, or the one that shows while there is none. */
  last(shown: Value): Value {
    const last = this.#values.at(-1);
    return last ? last.value : shown;
  }

  /** Sends one, and gives the answer to it. */
  async send<Answer>(value: Value, set: (value: Value) => Answer): Promise<Awaited<Answer>> {
    const sent = { value };
    this.#values = [...this.#values, sent];
    try {
      return await set(value);
    } finally {
      this.#values = this.#values.filter((each) => each !== sent);
    }
  }
}
