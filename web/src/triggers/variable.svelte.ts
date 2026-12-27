import { part, type VariableInput, type VariableView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import type { AskedChange, SentChange, VariableChanges } from "./here.svelte.ts";

const messages = part("triggers");

/**
 * The variable selected. Each change of it is sent at once, and shows before the core has answered. One that would hold the
 * map's script back waits for the user's word. What is kept of them goes with the map (`VariableChanges`).
 */
export class ChosenVariable {
  readonly #editor: Pick<TriggerEditor, "cardOf" | "done" | "here" | "item">;

  constructor(editor: Pick<TriggerEditor, "cardOf" | "done" | "here" | "item">) {
    this.#editor = editor;
  }

  get #changes(): VariableChanges {
    return this.#editor.here.variables;
  }

  /** Null while none is selected. */
  readonly now: VariableView | null = $derived.by(() => {
    const { asked } = this.#changes;
    const held = this.#held(this.#editor.item?.id ?? -1);
    return held && asked?.id === held.id ? { ...held, ...asked.change } : held;
  });

  /** Why the core refused the last change of it; "" when it did not. */
  get refused(): string {
    const { refused } = this.#changes;
    return refused && refused.id === this.now?.id ? refused.why : "";
  }

  /** The change of it that waits for the user's word, with the triggers it would empty; null for none. */
  get asks(): { name: string; toArray: boolean; emptied: string[] } | null {
    const { id, change, emptied } = this.#changes.asked ?? {};
    if (id === undefined || id !== this.now?.id || !emptied?.length) return null;
    const name = this.#held(id)?.name ?? "";
    return { name, toArray: change?.type === undefined, emptied };
  }

  /** Changes it. Gives whether the core took it. */
  readonly set = async (change: Partial<VariableInput>): Promise<boolean> => {
    if (!this.now) return false;
    const changes = this.#changes;
    const { id } = this.now;
    // What was picked before it shows already, so this one goes with it, or takes it back.
    const before = changes.asked?.id === id ? changes.asked.change : {};
    const asked: AskedChange = { id, change: { ...before, ...change }, emptied: null };
    // Only another type takes values away, and an array those of the events that wait for the variable.
    if (asked.change.type === undefined && !asked.change.isArray) {
      changes.asked = null;
      return this.#send(id, asked.change);
    }
    changes.asked = asked;
    const emptied = await this.#emptied(asked);
    if (changes !== this.#changes || changes.asked !== asked) return false;
    if (emptied.length > 0) {
      changes.asked = { ...asked, emptied };
      return false;
    }
    return this.answer(true);
  };

  /** The user's word on the change that waits. */
  readonly answer = async (goOn: boolean): Promise<boolean> => {
    const { asked } = this.#changes;
    this.leave();
    return asked !== null && goOn && this.#send(asked.id, asked.change);
  };

  /** Another item is selected: what was not sent yet of this one is given up. */
  leave(): void {
    this.#changes.asked = null;
  }

  /** A variable as it is once the core has all that was sent, or what was sent before others. */
  #held(id: number, sent = this.#changes.sent): VariableView | null {
    const variable = this.#editor.cardOf(id)?.variable;
    if (!variable) return null;
    const changes = sent.filter((each) => each.id === id).map(({ change }) => change);
    return Object.assign({}, variable, ...changes);
  }

  async #emptied({ id, change }: AskedChange): Promise<string[]> {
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
    const changes = this.#changes;
    let held = this.#held(id);
    let before = changes.sent;
    if (!held) return false;
    const sent: SentChange = { id, change, refused: false };
    changes.sent = [...before, sent];
    changes.refused = null;
    let why = await this.#ask(id, { ...inputOf(held), ...change });
    // With what was refused before it in it, it was refused for that: it goes once more without.
    while (why !== null && before.some((each) => each.id === id && each.refused)) {
      before = changes.sent.slice(0, changes.sent.indexOf(sent));
      held = changes === this.#changes ? this.#held(id, before) : null;
      if (!held) break;
      why = await this.#ask(id, { ...inputOf(held), ...change });
    }
    sent.refused = why !== null;
    changes.sent = changes.sent.filter((each) => each !== sent);
    if (why !== null) changes.refused = { id, why };
    return why === null;
  }

  #ask(id: number, variable: VariableInput): Promise<string | null> {
    return this.#editor.done(messages.setVariable({ id, variable }));
  }
}

const inputOf = ({ name, type, isArray, size, initial }: VariableView): VariableInput => ({
  name,
  type,
  isArray,
  size,
  initial,
});
