import {
  type BlockView,
  type FunctionKind,
  type FunctionPlace,
  type FunctionView,
  type MapPick,
  type ParameterKind,
  part,
} from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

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

  /** Asks which function to add. */
  askNew(trigger: number, kind: FunctionKind, place: FunctionPlace = {}): void {
    this.#editor.here.dialog = { adding: { trigger, kind, place } };
  }

  /** Asks which function goes in the place of one. */
  askChange(trigger: number, function_: FunctionView): void {
    this.#editor.here.dialog = { changing: { trigger, function: function_ } };
  }

  /** Has the function picked that a dialog asked for. */
  readonly picked = async (name: string): Promise<void> => {
    const { adding, changing } = this.#editor.here.dialog;
    this.#editor.closeDialog();
    if (adding) await this.#editor.edit(messages.addFunction({ ...adding, name }));
    if (changing) {
      const { trigger, function: function_ } = changing;
      await this.#editor.edit(messages.changeFunction({ trigger, path: function_.path, name }));
    }
  };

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

  // Parameters. A dialog has one open, and those inside it open on top of it.

  openParameter(trigger: number, path: string): void {
    this.#editor.here.dialog = { parameters: { trigger, paths: [path] } };
  }

  openInner(path: string): void {
    const { parameters } = this.#editor.here.dialog;
    if (!parameters) return;
    const { trigger, paths } = parameters;
    this.#editor.here.dialog = { parameters: { trigger, paths: [...paths, path] } };
  }

  /** Closes the parameter that shows, and goes back to the one it is inside. */
  closeParameter(path: string): void {
    const { parameters } = this.#editor.here.dialog;
    if (!parameters) return;
    const { trigger, paths } = parameters;
    const around = paths.slice(0, paths.indexOf(path));
    this.#editor.here.dialog = around.length > 0 ? { parameters: { trigger, paths: around } } : {};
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
