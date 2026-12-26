import { part, type VariableInput, type VariableView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

const messages = part("triggers");

/** The variable selected. Each change of it is sent at once, and shows before the core has answered. */
export class ChosenVariable {
  readonly #editor: Pick<TriggerEditor, "cardOf" | "done" | "item">;
  /** What was sent, until the map has it: the next change starts from it. */
  #sent = $state.raw<{ id: number; change: Partial<VariableInput> } | null>(null);
  /** Why the core refused the last change, and of which variable. */
  #refused = $state.raw<{ id: number; why: string } | null>(null);

  constructor(editor: Pick<TriggerEditor, "cardOf" | "done" | "item">) {
    this.#editor = editor;
  }

  /** Null while none is selected. */
  readonly now: VariableView | null = $derived.by(() => {
    const variable = this.#editor.cardOf(this.#editor.item?.id ?? -1)?.variable;
    if (!variable) return null;
    return this.#sent?.id === variable.id ? { ...variable, ...this.#sent.change } : variable;
  });

  /** Why the core refused the last change of it; "" when it did not. */
  get refused(): string {
    return this.#refused && this.#refused.id === this.now?.id ? this.#refused.why : "";
  }

  /** Changes it. Gives whether the core took it. */
  readonly set = async (change: Partial<VariableInput>): Promise<boolean> => {
    if (!this.now) return false;
    const { id, name, type, isArray, size, initial } = this.now;
    const variable = { name, type, isArray, size, initial, ...change };
    const sent = { id, change: variable };
    this.#sent = sent;
    this.#refused = null;
    const why = await this.#editor.done(messages.setVariable({ id, variable }));
    if (this.#sent === sent) this.#sent = null;
    if (why !== null) this.#refused = { id, why };
    return why === null;
  };
}
