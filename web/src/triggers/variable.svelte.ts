import { part, type VariableInput, type VariableView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import type { AskedChange, SentChange, VariableChanges } from "./here.svelte.ts";

const messages = part("triggers");

type Editor = Pick<TriggerEditor, "cardOf" | "catalog" | "done" | "here" | "item" | "warn">;

/**
 * The variable selected. Each change of it is sent at once, and shows before the core has answered. One that would hold the
 * map's script back waits for the user's word. What is kept of them goes with the map (`VariableChanges`).
 */
export class ChosenVariable {
  readonly #editor: Editor;
  /** The variable whose boxes show, which say why one was refused; null for none. */
  #boxes: number | null = null;
  /** Ends once all that was sent is answered. */
  #sending: Promise<unknown> = Promise.resolve();

  constructor(editor: Editor) {
    this.#editor = editor;
  }

  get #changes(): VariableChanges {
    return this.#editor.here.variables;
  }

  /** Null while none is selected. */
  readonly now: VariableView | null = $derived.by(() => {
    const { asked } = this.#changes;
    const held = this.#held(this.#editor.item?.id ?? -1);
    return held && asked?.id === held.id ? this.#changed(held, asked.change) : held;
  });

  /** Why the core refused the last change of it; "" when it did not. */
  get refused(): string {
    const { refused } = this.#changes;
    return refused && refused.id === this.now?.id ? refused.why : "";
  }

  /** The boxes of a variable show. Gives what to call once they are gone, and with them what was refused: the status bar says why. */
  shows(id: number): () => void {
    this.#boxes = id;
    return () => {
      if (this.#boxes === id) this.#boxes = null;
      const { refused } = this.#changes;
      if (refused?.id !== id) return;
      this.#changes.refused = null;
      if (this.#held(id)) this.#editor.warn(refused.why);
    };
  }

  /** What was refused is gone from its box. */
  dropped(id: number, what: keyof VariableInput): void {
    const { refused } = this.#changes;
    if (refused?.id === id && what in refused.change) this.#changes.refused = null;
  }

  /** The change of it that waits for the user's word, with the triggers it would empty; null for none. */
  get asks(): { name: string; toArray: boolean; emptied: string[] } | null {
    const { id, change, emptied } = this.#changes.asked ?? {};
    if (id === undefined || id !== this.now?.id || !emptied?.length) return null;
    const name = this.#held(id)?.name ?? "";
    return { name, toArray: change?.type === undefined, emptied };
  }

  /** Changes one, by its id: another can be selected by the time that its box sends. Gives whether the core took it. */
  readonly set = async (id: number, change: Partial<VariableInput>): Promise<boolean> => {
    const changes = this.#changes;
    // What was picked before it shows already, so this one goes with it, or takes it back.
    const before = changes.asked?.id === id ? changes.asked.change : {};
    const asked: AskedChange = { id, change: { ...before, ...change }, emptied: null };
    // Only another type takes values away, and an array those of the events that wait for the variable.
    if (asked.change.type === undefined && !asked.change.isArray) {
      changes.asked = null;
      return this.#send(id, asked.change);
    }
    changes.asked = asked;
    // One before it that is refused is not to be in the question, which would be refused for that.
    await this.#sending;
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
    return changes.reduce<VariableView>((held, change) => this.#changed(held, change), variable);
  }

  /** A variable with a change that the map does not have yet. */
  #changed(variable: VariableView, change: Partial<VariableInput>): VariableView {
    const { type } = variable;
    const changed = { ...variable, ...change };
    if (change.initial === undefined) return changed;
    const types = this.#editor.catalog?.variableTypes ?? [];
    const presets = types.find(({ key }) => key === (change.type ?? type))?.presets ?? [];
    const isNamed = presets.some(({ value }) => value === change.initial);
    return { ...changed, typed: isNamed ? "" : change.initial };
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

  #send(id: number, change: Partial<VariableInput>): Promise<boolean> {
    const sending = this.#sendNow(id, change);
    this.#sending = Promise.all([this.#sending, sending]);
    return sending;
  }

  async #sendNow(id: number, change: Partial<VariableInput>): Promise<boolean> {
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
    if (why !== null) {
      if (this.#boxes === id && changes === this.#changes) changes.refused = { id, change, why };
      else this.#editor.warn(why);
    }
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
