import { part, type VariableInput, type VariableView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

const messages = part("triggers");

/** A change that was picked and not sent yet. */
type Asked = {
  id: number;
  change: Partial<VariableInput>;
  /** The triggers it would take a value away from that the script needs; null until the core has said. */
  emptied: string[] | null;
};

/**
 * The variable selected. Each change of it is sent at once, and shows before the core has answered. One that would hold the
 * map's script back waits for the user's word.
 */
export class ChosenVariable {
  readonly #editor: Pick<TriggerEditor, "cardOf" | "done" | "item">;
  /** What was sent, until the map has it: the next change starts from it. */
  #sent = $state.raw<{ id: number; change: Partial<VariableInput> } | null>(null);
  #asked = $state.raw<Asked | null>(null);
  /** Why the core refused the last change, and of which variable. */
  #refused = $state.raw<{ id: number; why: string } | null>(null);

  constructor(editor: Pick<TriggerEditor, "cardOf" | "done" | "item">) {
    this.#editor = editor;
  }

  /** Null while none is selected. */
  readonly now: VariableView | null = $derived.by(() => {
    const held = this.#held(this.#editor.item?.id ?? -1);
    return held && this.#asked?.id === held.id ? { ...held, ...this.#asked.change } : held;
  });

  /** Why the core refused the last change of it; "" when it did not. */
  get refused(): string {
    return this.#refused && this.#refused.id === this.now?.id ? this.#refused.why : "";
  }

  /** The change that waits for the user's word, with the triggers it would empty; null for none. */
  get asks(): { name: string; toArray: boolean; emptied: string[] } | null {
    const { id, change, emptied } = this.#asked ?? {};
    if (id === undefined || !emptied?.length) return null;
    const name = this.#held(id)?.name ?? "";
    return { name, toArray: change?.type === undefined, emptied };
  }

  /** Changes it. Gives whether the core took it. */
  readonly set = async (change: Partial<VariableInput>): Promise<boolean> => {
    if (!this.now) return false;
    const { id } = this.now;
    // Only another type takes values away, and an array those of the events that wait for the variable.
    if (change.type === undefined && !change.isArray) return this.#send(id, change);
    const before = this.#asked?.id === id ? this.#asked.change : {};
    const asked: Asked = { id, change: { ...before, ...change }, emptied: null };
    this.#asked = asked;
    const emptied = await this.#emptied(asked);
    if (this.#asked !== asked) return false;
    if (emptied.length > 0) {
      this.#asked = { ...asked, emptied };
      return false;
    }
    return this.answer(true);
  };

  /** The user's word on the change that waits. */
  readonly answer = async (goOn: boolean): Promise<boolean> => {
    const asked = this.#asked;
    this.#asked = null;
    return asked !== null && goOn && this.#send(asked.id, asked.change);
  };

  /** A variable as it is once the core has all that was sent. */
  #held(id: number): VariableView | null {
    const variable = this.#editor.cardOf(id)?.variable;
    if (!variable) return null;
    return this.#sent?.id === id ? { ...variable, ...this.#sent.change } : variable;
  }

  async #emptied({ id, change }: Asked): Promise<string[]> {
    const held = this.#held(id);
    if (!held) return [];
    try {
      return await messages.emptiedBySetVariable({ id, variable: { ...inputOf(held), ...change } });
    } catch {
      // The change itself is refused then too, which says why.
      return [];
    }
  }

  async #send(id: number, change: Partial<VariableInput>): Promise<boolean> {
    const held = this.#held(id);
    if (!held) return false;
    const variable = { ...inputOf(held), ...change };
    const sent = { id, change: variable };
    this.#sent = sent;
    this.#refused = null;
    const why = await this.#editor.done(messages.setVariable({ id, variable }));
    if (this.#sent === sent) this.#sent = null;
    if (why !== null) this.#refused = { id, why };
    return why === null;
  }
}

const inputOf = ({ name, type, isArray, size, initial }: VariableView): VariableInput => ({
  name,
  type,
  isArray,
  size,
  initial,
});
