import {
  type BlockView,
  type FunctionKind,
  type FunctionPlace,
  type FunctionView,
  type GivenValue,
  type Meaning,
  type MeaningsArgs,
  type ParameterChoices,
  part,
} from "../bridge/index.ts";
import { sendTyped, Underway } from "../controls/index.ts";
import { openIn, parametersOf, withInner } from "../functions/index.ts";
import type { OpenInTrigger, TriggerEditor } from "./editor.svelte.ts";
import { functionWith, placeBeside, spotOf } from "./functions.ts";
import { type ListKind, Writing, type WritingPlace } from "./here.svelte.ts";

const messages = part("triggers");

/** The place after everything in a block of a function. */
export function blockPlace(parent: FunctionView, { branch }: BlockView): FunctionPlace {
  return { parent: parent.path, branch };
}

/** How the user takes what the list has: Enter ends there, and Tab goes on. Away is a click on something else. */
export type Way = "enter" | "tab" | "click" | "away";

/** What is taken for a new line: a function of the game's, by its name, or what the core made of the words typed. */
export type Taken = Pick<Meaning, "kind" | "name" | "changes" | "test"> & {
  values: readonly (GivenValue | null)[];
};

/** The kinds that a trigger has lists of, in the order of those. */
export const listKinds: readonly FunctionKind[] = ["event", "condition", "action"];
const isListKind = (kind: FunctionKind): kind is ListKind => listKinds.includes(kind);

/** Whether a function is of a kind; for null, whether it is an event, a condition or an action. */
export const isOf = (function_: { kind: FunctionKind }, kind: ListKind | null): boolean =>
  kind ? function_.kind === kind : isListKind(function_.kind);

/** What the user does with the events, conditions and actions of a trigger, and with their parameters. */
export class FunctionActions {
  readonly #editor: TriggerEditor;
  /** The functions being switched on or off, by the trigger's id and their own. */
  readonly #switches = new Map<string, Underway<boolean>>();

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  // Lines. One is written at a time, in the trigger itself.

  /** Has the user write a new function, in a list of the trigger's own or in a block of one. */
  askNew(
    trigger: number,
    kind: FunctionKind,
    { parent, branch = 0 }: FunctionPlace = {},
    text = "",
  ): void {
    this.#write(trigger, kind, { parent: this.#idAt(trigger, parent), branch }, text);
  }

  /** Has the user write an event, a condition or an action, which goes last in the trigger's list of its kind. */
  askAny(trigger: number): void {
    this.#write(trigger, "action", { any: true });
  }

  /** Has the user write one under a function. */
  askUnder(trigger: number, { id, kind, path }: FunctionView, text = ""): void {
    this.#write(trigger, kind, { ...this.#listOf(trigger, path), after: id }, text);
  }

  /** Has the user pick another function for one. */
  askChange(trigger: number, { id, kind, path }: FunctionView): void {
    this.#write(trigger, kind, { ...this.#listOf(trigger, path), on: id, replaces: true });
  }

  /** What is typed on a line changes its values, or is a new one under it. */
  typeOn(trigger: number, { id, kind, path }: FunctionView, text: string): void {
    this.#write(trigger, kind, { ...this.#listOf(trigger, path), after: id, on: id }, text);
  }

  #write(trigger: number, kind: FunctionKind, place: Partial<WritingPlace>, text = ""): void {
    if (!isListKind(kind)) return;
    const { here } = this.#editor;
    // What is typed in the value that is open goes to that.
    sendTyped();
    this.close();
    this.#editor.select(trigger);
    const last = { any: false, parent: null, branch: 0, after: null, on: null, replaces: false };
    here.writing = new Writing({ ...last, trigger, kind, ...place }, text);
    here.reveals = "writing";
    this.#openBlocks(trigger, { ...place, parent: this.#pathOf(trigger, place.parent ?? null) });
  }

  /** Opens the block that a place is in and those around it, so that what goes there shows. */
  #openBlocks(trigger: number, place: FunctionPlace): void {
    const shown = this.#editor.triggerOf(trigger);
    if (!shown) return;
    let at: Pick<FunctionPlace, "parent" | "branch"> | null = place;
    while (at?.parent) {
      delete this.#editor.here.closed[`${this.#idAt(trigger, at.parent)} ${at.branch ?? 0}`];
      at = spotOf(shown, at.parent);
    }
  }

  readonly stopWriting = (): void => {
    const { here } = this.#editor;
    if (!here.writing) return;
    here.writing = null;
    here.rests = true;
  };

  /** Lets go of the line or the value that is open once what it was in or under has gone, as with an undo. */
  dropGone(): void {
    const { here, writing, parameter } = this.#editor;
    const trigger = here.writing?.place.trigger ?? here.parameter?.trigger;
    // While the trigger itself is not there, nobody knows.
    if (trigger === undefined || !this.#editor.triggerOf(trigger)) return;
    const isLineGone = here.writing !== null && !writing && !here.writing.isTaken;
    if (!isLineGone && (!here.parameter || parameter)) return;
    this.close();
    this.#rest();
  }

  /** The function that a line is to put another in the place of, or fill; null for none. */
  changedBy({ place: { trigger, on } }: Writing): FunctionView | null {
    return this.#at(trigger, this.#pathOf(trigger, on) ?? "");
  }

  /** What a line can mean. */
  meanings({ place, text, pointed }: Writing): Promise<Meaning[]> {
    const asks: MeaningsArgs = {
      trigger: place.trigger,
      place: this.#placeOf(place),
      kind: place.any ? null : place.kind,
      line: text,
      changes: place.replaces ? null : this.#pathOf(place.trigger, place.on),
      pointed: [...pointed],
    };
    return messages.meanings(asks);
  }

  /** Does what the user wrote. Gives why the core refused it, or null. */
  async take(writing: Writing, taken: Taken, way: Way): Promise<string | null> {
    const { trigger, on, replaces } = writing.place;
    const { kind, name, test, changes } = taken;
    const values = [...taken.values];
    const at = this.#pathOf(trigger, on);
    if (at !== null && changes) {
      const filling = messages.fillFunction({ trigger, path: at, values });
      return this.#took(writing, filling, () => this.#rest());
    }
    const place = this.#placeOf(writing.place);
    const making =
      at !== null && replaces
        ? messages.changeFunction({ trigger, path: at, name, values, test })
        : messages.addFunction({ trigger, kind, place, name, values, test });
    return this.#took(writing, making, (path) =>
      this.#goOn(trigger, path, taken, way, writing.next ?? ""),
    );
  }

  /** Waits for what a line became, and goes on from there while it is still the one that is written. */
  async #took<Made>(
    writing: Writing,
    making: Promise<Made>,
    goOn: (made: Made) => void,
  ): Promise<string | null> {
    writing.isTaken = true;
    const refused = await this.#editor.done(making);
    writing.isTaken = false;
    if (this.#editor.here.writing === writing) {
      if (refused === null) goOn(await making);
      return refused;
    }
    // The user went on, and its box is gone.
    if (refused !== null) this.#editor.warn(refused);
    return null;
  }

  /**
   * After a function was put in a trigger: it asks for the values that nothing was said of, when one of them is missing or the user
   * goes on with Tab. Else the next line is written, in the function's block when it has one.
   * @param text What was typed meanwhile, for the box that opens.
   */
  #goOn(trigger: number, path: string, { values, test }: Taken, way: Way, text: string): void {
    const { here } = this.#editor;
    const function_ = this.#at(trigger, path);
    here.writing = null;
    if (!function_) return;
    here.line = function_.id;
    here.reveals = function_.id;
    const known = values.flatMap((value, index) => (value ? [index] : []));
    const unknown = parametersOf(function_).filter((each) => !known.includes(indexOf(each.path)));
    const asks =
      unknown.length > 0 &&
      (way !== "enter" || known.length === 0 || unknown.some(({ kind }) => kind === "none"));
    if (asks && !test) {
      const first = way === "enter" ? unknown.find(({ kind }) => kind === "none") : undefined;
      this.#open(trigger, function_, (first ?? unknown[0])?.path ?? "", text);
      here.filling = { known, within: null };
    } else this.#after(trigger, function_, way !== "click", text);
  }

  /** After the last value of a function: into its first block that is empty, else a line under it, or nothing more. */
  #after(trigger: number, function_: FunctionView, more: boolean, text = ""): void {
    const block = function_.blocks.find(({ functions }) => functions.length === 0);
    if (block) this.askNew(trigger, block.kind, blockPlace(function_, block), text);
    else if (more) this.askUnder(trigger, function_, text);
    else this.#rest();
  }

  #placeOf({ trigger, parent, branch, after }: WritingPlace): FunctionPlace {
    const place = { parent: this.#pathOf(trigger, parent), branch };
    const shown = this.#editor.triggerOf(trigger);
    const path = this.#pathOf(trigger, after);
    const spot = shown && path ? spotOf(shown, path) : null;
    return spot ? placeBeside(spot, true) : place;
  }

  #listOf(trigger: number, path: string): Pick<WritingPlace, "parent" | "branch"> {
    const shown = this.#editor.triggerOf(trigger);
    const spot = shown && spotOf(shown, path);
    return { parent: this.#idAt(trigger, spot?.parent), branch: spot?.branch ?? 0 };
  }

  #idAt(trigger: number, path: string | null | undefined): number | null {
    return (path && this.#at(trigger, path)?.id) || null;
  }

  #pathOf(trigger: number, id: number | null): string | null {
    const shown = this.#editor.triggerOf(trigger);
    return (shown && functionWith(shown, id ?? -1)?.path) ?? null;
  }

  #at(trigger: number, path: string): FunctionView | null {
    const shown = this.#editor.triggerOf(trigger);
    const spot = shown && spotOf(shown, path);
    return spot?.list[spot.index] ?? null;
  }

  async copy(trigger: number, { path, kind }: FunctionView): Promise<void> {
    if (await this.#editor.edit(messages.copyFunction({ trigger, path }))) {
      this.#editor.copied = kind;
    }
  }

  paste(trigger: number, place: FunctionPlace): Promise<boolean> {
    this.#openBlocks(trigger, place);
    return this.#editor.edit(messages.pasteFunction({ trigger, place }));
  }

  /** Whether a function is on, by what it was set to last. */
  isOn(trigger: number, { id, enabled }: FunctionView): boolean {
    return this.#switches.get(`${trigger} ${id}`)?.last(enabled) ?? enabled;
  }

  async enable(trigger: number, { id, path }: FunctionView, enabled: boolean): Promise<void> {
    const key = `${trigger} ${id}`;
    const switches = this.#switches.get(key) ?? new Underway<boolean>();
    this.#switches.set(key, switches);
    await switches.send(enabled, (enabled) =>
      this.#editor.edit(messages.enableFunction({ trigger, path, enabled })),
    );
    if (!switches.any) this.#switches.delete(key);
  }

  delete(trigger: number, path: string): Promise<boolean> {
    return this.#editor.edit(messages.deleteFunction({ trigger, path }));
  }

  /** Moves a function to a place of the same trigger or another one. */
  move(trigger: number, path: string, target: number, place: FunctionPlace): Promise<boolean> {
    this.#openBlocks(target, place);
    return this.#editor.edit(messages.moveFunction({ trigger, path, target, place }));
  }

  // Parameters. One is open at a time, in place of its word.

  /** Opens a parameter of a function, as the user asks for it. */
  openParameter(trigger: number, function_: FunctionView, parameter: string): void {
    const { here } = this.#editor;
    // What is typed in the one that is open goes to that.
    sendTyped();
    this.#editor.select(trigger);
    here.writing = null;
    here.filling = null;
    here.line = function_.id;
    this.#open(trigger, function_, parameter);
  }

  #open(trigger: number, { id, path }: FunctionView, parameter: string, text = ""): void {
    const { here } = this.#editor;
    here.parameter = { trigger, function: id, path: parameter.slice(path.length + 1) };
    here.ahead = text;
  }

  /** Opens another parameter of the same line, such as the one around the one that is open. */
  readonly openBeside = (parameter: string, text = ""): void => {
    const { here } = this.#editor;
    const function_ = this.#holder;
    if (!function_ || !here.parameter) return;
    sendTyped();
    this.#open(here.parameter.trigger, function_, parameter, text);
  };

  /** The function whose line has the open parameter. */
  get #holder(): FunctionView | null {
    const open = this.#editor.here.parameter;
    const trigger = open && this.#editor.triggerOf(open.trigger);
    return trigger ? functionWith(trigger, open.function) : null;
  }

  close(): void {
    this.#editor.here.parameter = null;
    this.#editor.here.filling = null;
  }

  /** Closes the parameter that is open. The lines have the keys again. */
  readonly closeParameter = (): void => {
    const isThere = this.#holder !== null;
    this.close();
    if (isThere) this.#rest();
  };

  /** The lines have the keys again. */
  #rest(): void {
    const { here } = this.#editor;
    here.writing = null;
    here.rests = true;
  }

  /** What a parameter can be set to, once the core has said; null when it cannot. */
  choices(trigger: number, path: string): Promise<ParameterChoices | null> {
    return this.#editor.choicesFor(trigger, path);
  }

  /**
   * Has a parameter hold something, whatever shows.
   * @param holder The id of the function that it is one of: another one can have taken that one's place since.
   */
  send(
    trigger: number,
    path: string,
    holder: number,
    { kind, value, inside }: GivenValue,
  ): Promise<string | null> {
    return this.#editor.done(messages.setParameter({ trigger, path, kind, value, inside, holder }));
  }

  /**
   * Has the open parameter hold something, or stay as it is for null. The values inside a function are asked for then, and while they
   * are filled in one after the other the next one opens. Gives why the core refused it, or null.
   * @param since What was typed since, for the box that opens then.
   */
  set(value: GivenValue | null, way: Way, since = () => ""): Promise<string | null> {
    return this.#setOpen(
      value,
      way,
      async ({ trigger, held, function: { id } }) =>
        value ? this.send(trigger, held.path, id, value) : null,
      since,
    );
  }

  /** Has it hold a point of the map. */
  setPoint(x: number, y: number): Promise<string | null> {
    return this.#setOpen(null, "click", ({ trigger, held: { path }, function: { id } }) =>
      this.#editor.done(messages.setPoint({ trigger, path, x, y, holder: id })),
    );
  }

  async #setOpen(
    value: GivenValue | null,
    way: Way,
    send: (open: OpenInTrigger) => Promise<string | null>,
    since = () => "",
  ): Promise<string | null> {
    const { here, parameter: open } = this.#editor;
    const function_ = this.#holder;
    if (!open || !function_ || !here.parameter) return null;
    const { path } = here.parameter;
    // It can be the one around the one that was opened, which an undo took away. With another function there it would be that again.
    const shown = open.held.path.slice(function_.path.length + 1);
    if (shown !== path) here.parameter = { ...here.parameter, path: shown };
    const asked = here.parameter;
    const refused = await send(open);
    if (this.#editor.here.parameter === asked && this.#editor.parameter) {
      if (refused === null) this.#setDone(value, way, since());
      return refused;
    }
    // The user went on, and its box is gone.
    if (refused !== null) this.#editor.warn(refused);
    return null;
  }

  #setDone(value: GivenValue | null, way: Way, text: string): void {
    const { here, parameter: open } = this.#editor;
    if (!open || !here.parameter) return;
    const { held } = open;
    // What is typed is all there is to say, also where the core makes a function of it, as of the name of an order.
    const asksInside = value !== null && value.kind !== "value" && value.inside === null;
    const inside = held.function ? parametersOf(held.function)[0] : held.index;
    if (way === "tab") here.filling = { known: here.filling?.known ?? [], within: null };
    if (asksInside && inside) {
      here.filling ??= { known: [], within: here.parameter.path };
      this.openBeside(inside.path, text);
    } else if (here.filling && way !== "away") {
      this.step(1, way, text, way === "tab" && value?.kind !== "value");
    } else this.closeParameter();
  }

  /**
   * Goes to the value before or after the one that is open, as they are read. After the last comes a new line.
   * @param inner Whether the values that the open one is made of come after it, or are passed as they are.
   */
  step(by: 1 | -1, way: Way = "tab", text = "", inner = way === "tab"): void {
    const { here } = this.#editor;
    const function_ = this.#holder;
    const open = here.parameter;
    if (!function_ || !open) return;
    if (way === "tab") here.filling = { known: here.filling?.known ?? [], within: null };
    const next = this.#beside(function_, open.path, by, inner);
    if (next) this.openBeside(next, text);
    else if (by < 0) return;
    else if (here.filling?.within === null) {
      sendTyped();
      this.close();
      this.#after(open.trigger, function_, way === "tab", text);
    } else this.closeParameter();
  }

  /** The value read right before or after one, whatever it is in. One that a new line knows is passed, with all that is in it. */
  #beside(function_: FunctionView, path: string, by: 1 | -1, inner: boolean): string | null {
    const { known = [], within = null } = this.#editor.here.filling ?? {};
    // An undo can have taken away what was in it.
    const open = openIn(function_, path)?.held.path;
    const unknown = parametersOf(function_).filter((each) => !known.includes(indexOf(each.path)));
    const all = withInner(unknown).map((each) => each.path);
    const at = open === undefined ? -1 : all.indexOf(open);
    if (at < 0) return null;
    const others = by > 0 ? all.slice(at + 1) : all.slice(0, at).reverse();
    const next = others.find((each) => inner || !each.startsWith(`${open}/`));
    const isWithin = within === null || next?.startsWith(`${function_.path}/${within}/`);
    return (isWithin && next) || null;
  }
}

/** The place of a parameter among those of its function, by its path: 2 for `0/c1/p2`. */
const indexOf = (path: string): number => Number(path.slice(path.lastIndexOf("/p") + 2));
