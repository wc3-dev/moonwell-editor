import {
  type AiPlace,
  type AiWhenView,
  aiRules,
  errorText,
  FromMap,
  type FunctionEntry,
  type FunctionView,
  type ParameterChoices,
  type ParameterKind,
  part,
} from "../bridge/index.ts";
import type { Shell } from "../controls/index.ts";
import { type OpenParameter, openIn, parametersOf } from "../functions/index.ts";
import type { AiEditor } from "./editor.svelte.ts";

const messages = part("ai");

/** A parameter of a condition, as the core is asked about it. */
type InCondition = { id: string; place: AiPlace; index: number; path: string };

type Box = HTMLInputElement | HTMLTextAreaElement;

/** The condition of the line selected: one with a name, or the line's own. What it asks is one of the game's functions. */
export class Condition {
  readonly #editor: AiEditor;
  readonly #shell: Shell;
  readonly #functions: FromMap<object, FunctionEntry[]>;
  readonly #choices: FromMap<InCondition, ParameterChoices>;
  /** The box that the user asked for, until the inspector has the cursor in it: the condition's name, or the open value. */
  #asksFor = $state<"name" | "value" | null>(null);

  /** When the line selected counts; null for none, and for a line that counts always by its kind. */
  readonly when: AiWhenView | null = $derived.by(() => {
    const { ai, groupIndex, lines: chosen, list } = this.#editor;
    const line = chosen.one;
    if (!ai || line === null) return null;
    const lines = { ...ai, units: ai.groups[groupIndex]?.units ?? [] };
    switch (list) {
      case "builds":
      case "harvests":
      case "targets":
      case "units":
        return lines[list][line]?.when ?? null;
      default:
        return null;
    }
  });

  /** Whether the line selected is a condition, or has one of its own, and what that asks. */
  readonly asked: { asks: FunctionView | null } | null = $derived.by(() => {
    if (this.when?.condition === aiRules.ownCondition) return this.when;
    const { ai, lines, list } = this.#editor;
    const line = list === "conditions" ? lines.one : null;
    return (line !== null && ai?.conditions[line]) || null;
  });

  /** The parameter of it that is open, or the one around it when an undo took it away; null for none. */
  readonly parameter: OpenParameter | null = $derived.by(() => {
    const { here, readOnly } = this.#editor;
    const { parameter } = here;
    const asks = this.asked?.asks;
    return asks && parameter !== null && !readOnly ? openIn(asks, parameter) : null;
  });

  /** @param now What changes whenever an AI does. */
  constructor(editor: AiEditor, shell: Shell, now: () => string) {
    this.#editor = editor;
    this.#shell = shell;
    this.#functions = new FromMap(shell, [], () => messages.functions());
    this.#choices = new FromMap(shell, now, messages.choices);
  }

  /** What a condition can ask; empty until that is there. */
  get functions(): FunctionEntry[] {
    return this.#functions.get({}) ?? [];
  }

  #at(path: string): InCondition | null {
    const { lines, place, shown } = this.#editor;
    const index = lines.one;
    return shown && place && index !== null ? { id: shown.id, place, index, path } : null;
  }

  /** What a parameter of the condition can be set to; null until it is there. */
  choicesOf(path: string): ParameterChoices | null {
    const asked = this.#at(path);
    return asked && this.#choices.get(asked);
  }

  /** Why the core cannot say what it can be set to; "" when it can. */
  choicesProblem(path: string): string {
    const asked = this.#at(path);
    return asked ? this.#choices.problem(asked) : "";
  }

  /** Has the condition ask something else, or nothing for "", and opens its first parameter that has no value yet. */
  readonly setFunction = async (name: string): Promise<void> => {
    const { lines, place } = this.#editor;
    const index = lines.one;
    if (!place || index === null) return;
    const stays = this.#editor.staying();
    const make = (id: string) => messages.setFunction({ id, place, index, name });
    // Another line may have been selected meanwhile.
    if ((await this.#editor.change(make)) && stays() && lines.one === index) this.openFirst();
  };

  /** Opens the first parameter that has no value, or else the first. */
  openFirst(): void {
    const parameters = this.asked?.asks ? parametersOf(this.asked.asks) : [];
    const first = parameters.find(({ kind }) => kind === "none") ?? parameters[0];
    if (first) this.openParameter(first.path);
    else this.#editor.here.parameter = null;
  }

  /** Opens a parameter by its path. */
  readonly openParameter = (path: string): void => {
    const own = this.asked?.asks?.path;
    if (own === undefined) return;
    this.#editor.here.parameter = path.slice(own.length + 1);
    this.#asksFor = "value";
  };

  /** Goes back to the parameter around the one that is open, or closes the outermost. */
  readonly leaveParameter = (): void => {
    const around = this.parameter?.around.at(-1)?.path;
    if (around) this.openParameter(around);
    else this.#editor.here.parameter = null;
  };

  /** Lets go of what is open or asked for, as other lines are selected. */
  leave(): void {
    this.#editor.here.parameter = null;
    this.#asksFor = null;
  }

  /**
   * Gives why the core refused the value, or null. Once another parameter is open, the status bar says it.
   * @param holder The id of the function that it is one of: another one can have taken that one's place since.
   */
  async setParameter(
    path: string,
    holder: number,
    kind: ParameterKind,
    value: string,
  ): Promise<string | null> {
    const asked = this.#at(path);
    if (!asked) return null;
    // It can be the one around the one that was opened, which an undo took away. With another function there it would be that again.
    const own = this.asked?.asks?.path;
    if (own !== undefined && this.parameter?.held.path === path)
      this.#editor.here.parameter = path.slice(own.length + 1);
    try {
      await messages.setParameter({ ...asked, kind, value, holder });
      await this.#editor.caughtUp();
      return null;
    } catch (error) {
      const why = errorText(error);
      if (this.parameter?.held.path === path) return why;
      this.#shell.say(why, { warn: true });
      return null;
    }
  }

  /** Puts the cursor in the name of the condition selected. */
  askName(): void {
    this.#shell.unfold("inspector");
    this.#asksFor = "name";
  }

  /** Puts the cursor in a box, once the user asked for it. */
  #takes(what: "name" | "value", box: Box): void {
    if (this.#asksFor !== what) return;
    this.#asksFor = null;
    box.focus();
    box.select();
  }

  readonly nameBox = (box: Box): void => this.#takes("name", box);
  readonly valueBox = (box: Box): void => this.#takes("value", box);
}
