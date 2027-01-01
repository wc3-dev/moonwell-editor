import {
  type BlockView,
  type CardView,
  type CatalogView,
  errorText,
  FromMap,
  type FunctionCategory,
  type FunctionKind,
  type FunctionView,
  type ParameterChoices,
  part,
  type TreeItem,
  type TriggerTree,
  type TriggerUses,
  type TriggerView,
} from "../bridge/index.ts";
import { type MenuItem, PerMap, type Place, type Shell, sendTyped } from "../controls/index.ts";
import { type OpenParameter, openIn } from "../functions/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { isScript, nameOf, type ScriptEditor } from "../scripts/index.ts";
import { FunctionDrag } from "./drag.svelte.ts";
import { FunctionActions } from "./functionActions.ts";
import { functionWith, spotOf } from "./functions.ts";
import { Here, type Writing } from "./here.svelte.ts";
import { ItemActions } from "./itemActions.ts";
import { TriggerMap } from "./map.svelte.ts";
import { type TreeRow, treeRows } from "./tree.ts";
import { ChosenVariable } from "./variable.svelte.ts";

const messages = part("triggers");

/** The parameter that is open, with the trigger it is in. */
export type OpenInTrigger = OpenParameter & { trigger: number };

/** The trigger editor: the map's triggers in a tree, and the one selected on the stage. */
export class TriggerEditor {
  readonly lists: ObjectLists;
  readonly items = new ItemActions(this);
  readonly functions = new FunctionActions(this);
  readonly variable = new ChosenVariable(this);
  /** The map beside the triggers. */
  readonly map: TriggerMap;
  /** Dragging a function from its line. */
  readonly drag = new FunctionDrag(this);
  /** Whether the user asked for the filter of the contents, until it has the cursor. */
  asksFilter = $state(false);
  /** The toolbar's buttons that make something new, under which their menu opens. */
  makers = $state.raw<HTMLElement>();
  /** The script editor, which knows what was typed last in each script. */
  readonly scripts: ScriptEditor;
  readonly #shell: Shell;
  readonly #catalogs: FromMap<object, CatalogView>;
  readonly #cards: FromMap<{ category: number }, CardView[]>;
  readonly #choices: FromMap<{ trigger: number; path: string }, ParameterChoices>;
  #lastOpened: CardView | null = null;

  readonly #map = $derived.by(() => this.#shell.map?.id);
  readonly #here = new PerMap(() => new Here());

  /** What the user has open and selected here. Another map starts anew. */
  readonly here: Here = $derived.by(() => this.#here.of(this.#map));

  /** The game's functions; null until they are there. */
  readonly catalog: CatalogView | null = $derived.by(() => this.#catalogs.get({}));

  /** The icon of each category of functions. */
  readonly icons: ReadonlyMap<string, string> = $derived.by(
    () => new Map(this.catalog?.categories.map(({ key, icon }) => [key, icon])),
  );

  readonly #titles: ReadonlyMap<string, string> = $derived.by(
    () => new Map(this.catalog?.functions.map((each) => [`${each.kind} ${each.name}`, each.title])),
  );

  /**
   * The item selected. When it is gone it is the nearest category around it that is there still, else the map itself, as at first.
   * Null until the tree is there.
   */
  readonly item: TreeItem | null = $derived.by(() => {
    const { here } = this;
    const { items } = this.scripts;
    const selected = items.get(here.selected ?? -1);
    if (selected) {
      here.around = this.#around(selected).map(({ id }) => id);
      return selected;
    }
    const [root] = items.values();
    const [category] = here.around.flatMap((id) => items.get(id) ?? []);
    return category ?? root ?? null;
  });

  /** The category selected, or the one that the item selected is in, whose cards the core sends. Null for the map's own script. */
  readonly category: number | null = $derived.by(() => {
    const { item } = this;
    if (!item || item.kind === "root") return null;
    return item.kind === "category" ? item.id : item.parent;
  });

  /** What the core has of each item in that category (`CardView`); null until it is there. */
  readonly #shown: CardView[] | null = $derived.by(() => {
    const { category } = this;
    return category === null ? null : this.#cards.get({ category });
  });

  /**
   * What the stage shows of the item selected; null for a category and the map's own script. Until it is there it is the one before,
   * so the page does not blink.
   */
  readonly opened: CardView | null = $derived.by(() => {
    const { item } = this;
    const has = item !== null && item.kind !== "category" && item.kind !== "root";
    this.#lastOpened = has ? (this.cardOf(item.id) ?? this.#lastOpened) : null;
    return this.#lastOpened;
  });

  /** The rows of the tree. */
  readonly rows: TreeRow[] = $derived.by(() =>
    treeRows(this.tree?.items ?? [], this.isOpen, this.here.filter),
  );

  /** The line that is written, for as long as what it is in is there, and what it is under is in that. */
  readonly writing: Writing | null = $derived.by(() => {
    const { writing } = this.here;
    const trigger = writing && this.triggerOf(writing.place.trigger);
    if (!trigger || this.trigger?.id !== trigger.id) return null;
    const { parent, branch, after, on } = writing.place;
    const pathOf = (id: number) => functionWith(trigger, id)?.path;
    const around = parent === null ? null : pathOf(parent);
    const isThere = [after, on].every((id) => {
      const spot = id === null ? { parent: around, branch } : spotOf(trigger, pathOf(id) ?? "");
      return spot?.parent === around && spot?.branch === branch;
    });
    return around !== undefined && isThere ? writing : null;
  });

  /**
   * The parameter that is open, or the one around it when an undo took the function away that it was one of. Null for none: it
   * goes with its function.
   */
  readonly parameter: OpenInTrigger | null = $derived.by(() => {
    const open = this.here.parameter;
    const trigger = this.triggerOf(open?.trigger ?? -1);
    const function_ = trigger && functionWith(trigger, open?.function ?? -1);
    if (!open || !function_ || this.item?.id !== trigger.id) return null;
    const inside = openIn(function_, open.path);
    return inside && { trigger: trigger.id, ...inside };
  });

  constructor(shell: Shell, lists: ObjectLists, scripts: ScriptEditor) {
    this.#shell = shell;
    this.lists = lists;
    this.map = new TriggerMap(this, shell);
    this.scripts = scripts;
    this.#catalogs = new FromMap(shell, [], () => messages.catalog());
    // The sentences have the names of objects, and of what is on the map.
    const parts = ["triggers", "objects", "terrain", "sounds"];
    this.#cards = new FromMap(shell, parts, messages.cards);
    // Some values are the paths of imported files.
    this.#choices = new FromMap(shell, [...parts, "imports"], messages.choices);
  }

  get tree(): TriggerTree | null {
    return this.scripts.tree;
  }

  /** Whether the triggers cannot be edited; the tree says why. */
  get readOnly(): boolean {
    return this.tree?.problem !== null;
  }

  /** Why the triggers cannot be shown; "" when they can. */
  get problem(): string {
    const { category } = this;
    const cards = category === null ? "" : this.#cards.problem({ category });
    return this.scripts.problem || this.#catalogs.problem({}) || cards;
  }

  /** Whether what is in a category shows. With a filter it does, whatever the user closed. */
  readonly isOpen = (item: TreeItem): boolean =>
    this.#isFiltered || (this.here.toggled[item.id] ?? item.expanded);

  get #isFiltered(): boolean {
    return this.here.filter.trim() !== "";
  }

  itemOf(id: number): TreeItem | undefined {
    return this.scripts.items.get(id);
  }

  /** The categories that an item is in, the nearest first. A damaged file can have one in itself. */
  #around(item: TreeItem): TreeItem[] {
    const around: TreeItem[] = [];
    let next = this.itemOf(item.parent ?? -1);
    while (next && next.kind !== "root" && !around.includes(next)) {
      around.push(next);
      next = this.itemOf(next.parent ?? -1);
    }
    return around;
  }

  /** What the core has of an item in the category that is selected or around what is; undefined for any other. */
  cardOf(id: number): CardView | undefined {
    return this.#shown?.find((card) => card.id === id);
  }

  /** The same of a trigger; null for none. */
  triggerOf(id: number): TriggerView | null {
    return this.cardOf(id)?.trigger ?? null;
  }

  /** The text of a script, as the user left it here or in the script editor. */
  codeOf(trigger: TriggerView): string {
    const { id } = trigger;
    // What shows of it gets what is new a moment later.
    const { code } = this.triggerOf(id) ?? trigger;
    const category = this.itemOf(id)?.parent ?? -1;
    return this.scripts.newest(id, code ?? "", (message) =>
      this.#cards.isAfter({ category }, message),
    );
  }

  /** A function's title after its category's, such as `Unit - Kill Unit`. */
  titleOf({ kind, name, title }: FunctionView): string {
    return this.#titles.get(`${kind} ${name}`) ?? title;
  }

  /** The category of a function, whose icon and name World Editor shows; undefined when the game has none of it. */
  categoryOf({ category }: FunctionView): FunctionCategory | undefined {
    return this.catalog?.categories.find(({ key }) => key === category);
  }

  /** What a parameter of a trigger can be set to; null until it is there. */
  choicesOf(trigger: number, path: string): ParameterChoices | null {
    return this.#choices.get({ trigger, path });
  }

  /** The same once it is there; null when the core cannot say. */
  async choicesFor(trigger: number, path: string): Promise<ParameterChoices | null> {
    await this.#choices.caughtUp({ trigger, path });
    return this.choicesOf(trigger, path);
  }

  /** Why the core cannot say what it can be set to; "" when it can. */
  choicesProblem(trigger: number, path: string): string {
    return this.#choices.problem({ trigger, path });
  }

  /** The triggers that name some things on the map in the script. */
  readonly usesOf = (names: string[]): Promise<TriggerUses> => messages.uses({ names });

  /** Opens an item for another page, which may ask before the tree was read. */
  readonly go = async (id: number): Promise<void> => {
    await this.scripts.caughtUp();
    this.open(id);
  };

  /** Shows a short message in the status bar. */
  warn(text: string): void {
    this.#shell.say(text, { warn: true });
  }

  /** Waits for an edit until the page shows it. Gives why the core refused it, or null. */
  async done(edit: Promise<unknown>): Promise<string | null> {
    try {
      await edit;
      const { category } = this;
      const cards = category === null ? null : this.#cards.caughtUp({ category });
      await Promise.all([this.scripts.caughtUp(), cards]);
      return null;
    } catch (error) {
      return errorText(error);
    }
  }

  /** The same, and says it. True when the edit worked. */
  async edit(edit: Promise<unknown>): Promise<boolean> {
    const refused = await this.done(edit);
    if (refused !== null) this.warn(refused);
    return refused === null;
  }

  // Selecting.

  /** Selects an item, which the stage shows, and opens the categories it is in. */
  readonly select = (id: number): void => {
    const item = this.itemOf(id);
    if (!item) return;
    const { here } = this;
    if (id !== here.selected) {
      // What is typed is for what is selected still.
      sendTyped();
      this.#leave();
    }
    here.selected = id;
    for (const category of this.#around(item)) here.toggled[category.id] = true;
    this.visit();
  };

  /** Opens a script in the script editor, and selects anything else. */
  readonly open = (id: number): void => {
    const item = this.itemOf(id);
    if (!item) return;
    if (isScript(item)) this.openScript(id);
    else this.select(id);
  };

  /** Whether what was selected has gone, and what it was in shows. */
  get hasFallenBack(): boolean {
    const { selected } = this.here;
    return selected !== null && this.item !== null && this.item.id !== selected;
  }

  /** What the stage shows is a place to go back to. */
  visit(): void {
    const place = this.placeNow();
    if (place) this.#shell.visit(place);
  }

  /** That place; null until the triggers are there. */
  readonly placeNow = (): Place | null => {
    const { item } = this;
    if (!item) return null;
    const { id } = item;
    return {
      key: `triggers:${id}`,
      name: () => nameOf(this.itemOf(id) ?? item),
      note: "",
      there: () => this.itemOf(id) !== undefined,
      show: () => this.select(id),
    };
  };

  /** What was open of the item selected, or asked for in it, is not when the user comes back to it. */
  #leave(): void {
    this.here.writing = null;
    this.here.line = null;
    this.functions.close();
    this.variable.leave();
  }

  /** Opens a category or closes it. With a filter nobody would see it. */
  toggle(item: TreeItem): void {
    if (!this.#isFiltered) this.here.toggled[item.id] = !this.isOpen(item);
  }

  /** Whether the user closed a block of a function. */
  isClosed({ id }: FunctionView, { branch }: BlockView): boolean {
    return this.here.closed[`${id} ${branch}`] ?? false;
  }

  toggleBlock(function_: FunctionView, block: BlockView): void {
    this.here.closed[`${function_.id} ${block.branch}`] = !this.isClosed(function_, block);
  }

  /** Opens a menu at the mouse, for what a right click was on and nothing around it. */
  openMenu(event: MouseEvent, items: MenuItem[]): void {
    event.preventDefault();
    event.stopPropagation();
    this.here.menu = { items, at: { x: event.clientX, y: event.clientY } };
  }

  /** Opens the menu of what can be made under the toolbar's buttons for that. */
  openMakers(items: MenuItem[]): void {
    const { left = 0, bottom = 0 } = this.makers?.getBoundingClientRect() ?? {};
    this.here.menu = { items, at: { x: left, y: bottom } };
  }

  /** The trigger selected, which a new event, condition or action goes to; null for none that takes them. */
  get trigger(): TreeItem | null {
    return this.item?.kind === "trigger" && !this.readOnly ? this.item : null;
  }

  /** The trigger or script selected when it has such a switch, as the stage shows; null for none. */
  switchable(option: "enabled" | "initiallyOn"): TriggerView | null {
    const trigger = this.item && !this.readOnly ? this.triggerOf(this.item.id) : null;
    if (!trigger || trigger.kind === "comment") return null;
    return option === "initiallyOn" && trigger.kind === "script" ? null : trigger;
  }

  /** Opens a script in the script editor. */
  readonly openScript = (id: number): void => this.scripts.open(id);

  // What was copied goes with the map: read again, it has nothing copied.

  /** The kind of the function copied, which a paste adds; null for none. */
  get copied(): FunctionKind | null {
    const { copied } = this.here;
    return copied && copied.map === this.#shell.map?.info ? copied.kind : null;
  }

  set copied(kind: FunctionKind | null) {
    const map = this.#shell.map?.info;
    this.here.copied = map && kind ? { map, kind } : null;
  }

  /** Has the user type what the contents are filtered by, and brings them back when they are folded away. */
  readonly filterContents = (): void => {
    this.unfoldContents();
    this.asksFilter = true;
  };

  unfoldContents(): void {
    this.#shell.unfold("contents");
  }

  /** The first key of a command, as a menu shows it. */
  keyOf(command: string): string {
    return this.#shell.keyOf(command);
  }

  hasKey(press: KeyboardEvent): boolean {
    return this.#shell.hasKey(press);
  }
}
