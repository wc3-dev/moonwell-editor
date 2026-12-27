import {
  type BlockView,
  type FunctionEntry,
  type FunctionKind,
  type FunctionPlace,
  type FunctionView,
  type MapPick,
  type ParameterKind,
  part,
} from "../bridge/index.ts";
import { parametersOf } from "../functions/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { functionWith, spotOf } from "./functions.ts";
import { type AskedGoal, functionKey, type ListKind } from "./here.svelte.ts";

const messages = part("triggers");

/** The place after everything in a block of a function. */
export function blockPlace(parent: FunctionView, { branch }: BlockView): FunctionPlace {
  return { parent: parent.path, branch };
}

/** What the user does with the events, conditions and actions of a trigger, and with their parameters. */
export class FunctionActions {
  readonly #editor: TriggerEditor;

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  /** Shows the functions of a kind on the shelf, or null for all. The one picked goes to the end of the trigger selected. */
  show(kind: ListKind | null): void {
    const { here } = this.#editor;
    here.goal = null;
    this.#offer(kind);
  }

  #offer(kind: ListKind | null): void {
    const { offer } = this.#editor.here;
    if (kind !== offer.kind) offer.category = "";
    offer.kind = kind;
  }

  /** Asks on the shelf which function to add. */
  askNew(trigger: number, kind: FunctionKind, place: FunctionPlace = {}): void {
    const { parent, branch = 0 } = place;
    this.#ask(trigger, kind, { parent: this.#idAt(trigger, parent), branch, changes: null });
  }

  /** Asks on the shelf for an event, a condition or an action, which goes last in the trigger's list of its kind. */
  askAny(trigger: number): void {
    this.#ask(trigger, null, { parent: null, branch: 0, changes: null });
  }

  /** Asks on the shelf which function goes in the place of one. */
  askChange(trigger: number, { id, kind, name }: FunctionView): void {
    this.#ask(trigger, kind, { parent: null, branch: 0, changes: id }, name);
  }

  #ask(
    trigger: number,
    kind: FunctionKind | null,
    goal: Omit<AskedGoal, "trigger">,
    name = "",
  ): void {
    if (kind === "call") return;
    const { here } = this.#editor;
    this.#editor.select(trigger);
    here.goal = { trigger, ...goal };
    this.#offer(kind);
    const chosen = kind && functionKey(kind, name);
    Object.assign(here.offer, { category: "", text: "", chosen: chosen ?? "" });
    this.#editor.askFunction();
  }

  #idAt(trigger: number, path: string | null | undefined): number | null {
    const shown = this.#editor.triggerOf(trigger);
    const spot = shown && path ? spotOf(shown, path) : null;
    return spot?.list[spot.index]?.id ?? null;
  }

  /** Puts the function picked on the shelf where it goes, and opens its first parameter. */
  async put({ kind, name }: Pick<FunctionEntry, "kind" | "name">): Promise<void> {
    const { goal, here } = this.#editor;
    if (!goal) return;
    const { trigger, place, changes } = goal;
    if (changes === null) {
      await this.add(trigger, kind, name, place);
    } else if (await this.#editor.edit(messages.changeFunction({ trigger, path: changes, name }))) {
      here.goal = null;
      this.#openFirst(trigger, changes);
    }
  }

  /** Adds a function at a place of a trigger, and opens its first parameter. */
  async add(
    trigger: number,
    kind: FunctionKind,
    name: string,
    place: FunctionPlace,
  ): Promise<void> {
    const adding = messages.addFunction({ trigger, kind, place, name });
    if (await this.#editor.edit(adding)) this.#openFirst(trigger, await adding);
  }

  /** Shows a function that was put on a card, and opens its first parameter that has no value, or else its first. */
  #openFirst(trigger: number, path: string): void {
    const shown = this.#editor.triggerOf(trigger);
    const spot = shown && spotOf(shown, path);
    const function_ = spot?.list[spot.index];
    if (!function_) return;
    this.#editor.select(trigger);
    this.#editor.here.reveals = function_.id;
    const parameters = parametersOf(function_);
    const first = parameters.find(({ kind }) => kind === "none") ?? parameters[0];
    this.#editor.here.parameter = first
      ? { trigger, function: function_.id, path: first.path.slice(path.length + 1) }
      : null;
  }

  async copy(trigger: number, { path, kind }: FunctionView): Promise<void> {
    if (await this.#editor.edit(messages.copyFunction({ trigger, path }))) {
      this.#editor.copied = kind;
    }
  }

  paste(trigger: number, place: FunctionPlace): Promise<boolean> {
    return this.#editor.edit(messages.pasteFunction({ trigger, place }));
  }

  enable(trigger: number, path: string, enabled: boolean): Promise<boolean> {
    return this.#editor.edit(messages.enableFunction({ trigger, path, enabled }));
  }

  delete(trigger: number, path: string): Promise<boolean> {
    return this.#editor.edit(messages.deleteFunction({ trigger, path }));
  }

  /** Moves a function to a place of the same trigger or another one, counted without it. */
  move(trigger: number, path: string, target: number, place: FunctionPlace): Promise<boolean> {
    return this.#editor.edit(messages.moveFunction({ trigger, path, target, place }));
  }

  // Parameters. One is open at a time, in the inspector.

  /** Opens a parameter of a function on a card, as the user asks for it. */
  openParameter(trigger: number, { id, path }: FunctionView, parameter: string): void {
    this.#editor.select(trigger);
    this.#editor.here.parameter = {
      trigger,
      function: id,
      path: parameter.slice(path.length + 1),
    };
    this.#editor.askValue();
  }

  /** Opens another parameter of the same function on the card: one inside the one that is open, around it or beside it. */
  readonly openBeside = (parameter: string): void => {
    const { here, parameter: open } = this.#editor;
    const trigger = open && this.#editor.triggerOf(open.trigger);
    const function_ = trigger && functionWith(trigger, here.parameter?.function ?? -1);
    if (function_) this.openParameter(open.trigger, function_, parameter);
  };

  /** Closes the parameter that is open, and goes back to the one it is inside. Gives whether there is one. */
  closeParameter(): boolean {
    const { parameter } = this.#editor;
    const around = parameter?.around.at(-1);
    if (around?.path) this.openBeside(around.path);
    else this.#editor.here.parameter = null;
    return Boolean(around?.path);
  }

  /** Gives why the core refused the value, or null. */
  setParameter(
    trigger: number,
    path: string,
    kind: ParameterKind,
    value: string,
  ): Promise<string | null> {
    return this.#editor.done(messages.setParameter({ trigger, path, kind, value }));
  }

  /** Has the user point at something on the map, which the parameter then holds. The page is away meanwhile. */
  async pick(trigger: number, path: string, what: MapPick): Promise<void> {
    const picked = await this.#editor.pick?.(what);
    if (!picked) return;
    await this.#editor.edit(
      "script" in picked
        ? messages.setParameter({ trigger, path, kind: "variable", value: picked.script })
        : messages.setPoint({ trigger, path, ...picked }),
    );
  }
}
