import type { FieldView, NewValue } from "../bridge/index.ts";
import { typing } from "../controls/index.ts";

const pause = 400;

const keyOf = ({ id, level }: Pick<FieldView, "id" | "level">): string => `${id}:${level}`;

/**
 * The texts typed for one object. They are sent a moment after the user types, together, and closing sends what waits still
 * (mdlsvensson, 2026-11-02). Made while the editor starts, and gone with it.
 */
export class Drafts {
  /** Why the last ones were refused; "" when they were not. */
  problem = $state("");
  #typed = $state<Record<string, NewValue & { value: string }>>({});
  /** What the object has, as far as the core has answered. */
  readonly #has = new Map<string, string>();
  /** What was sent last of each, until that is answered. */
  readonly #sent = new Map<string, NewValue & { value: string }>();
  readonly #send: (values: NewValue[]) => Promise<string | null>;
  /** Those sent and not answered yet. */
  readonly #onTheWay = new Set<Promise<string | null>>();
  #timer: ReturnType<typeof setTimeout> | undefined;
  #stopTyping: (() => void) | null = null;

  constructor(send: (values: NewValue[]) => Promise<string | null>) {
    this.#send = send;
    $effect(() => () => this.#wait(false));
  }

  /** A field's text as it was typed, or as the object has it. */
  textOf(field: FieldView): string {
    return this.#typed[keyOf(field)]?.value ?? field.value;
  }

  type(field: FieldView, value: string): void {
    const key = keyOf(field);
    if (!this.#has.has(key)) this.#has.set(key, field.value);
    this.#typed[key] = { field: field.id, level: field.level, value };
    this.#wait(true);
  }

  /** Sends the texts not sent yet as one edit. Gives why they were refused. */
  readonly send = async (): Promise<string | null> => {
    this.#wait(false);
    const waiting = Object.entries(this.#typed).filter(
      ([key, { value }]) => (this.#sent.get(key)?.value ?? this.#has.get(key)) !== value,
    );
    if (waiting.length === 0) return null;
    const sent = waiting.map(([key, value]) => [key, { ...value }] as const);
    for (const [key, value] of sent) this.#sent.set(key, value);
    const answer = this.#send(sent.map(([, value]) => value));
    this.#onTheWay.add(answer);
    const problem = await answer.finally(() => this.#onTheWay.delete(answer));
    for (const [key, value] of sent) {
      if (problem === null) this.#has.set(key, value.value);
      // Another text may have been sent meanwhile, which the object is to have then.
      if (this.#sent.get(key) === value) this.#sent.delete(key);
    }
    this.problem = problem ?? "";
    return problem;
  };

  /**
   * Sends what waits, and gives whether the editor may close. A text that was refused keeps it open, to be mended; closing it
   * once more gives the text up.
   */
  async close(): Promise<boolean> {
    const shown = this.problem;
    const known = (problem: string | null) => problem === null || problem === shown;
    const answers = await Promise.all(this.#onTheWay);
    return answers.every(known) && known(await this.send());
  }

  /** While a text waits, saving the map sends it first. */
  #wait(waits: boolean): void {
    clearTimeout(this.#timer);
    if (waits) {
      this.#timer = setTimeout(this.send, pause);
      this.#stopTyping ??= typing(this.send);
    } else {
      this.#stopTyping?.();
      this.#stopTyping = null;
    }
  }
}
