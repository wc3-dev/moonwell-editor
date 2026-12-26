import {
  type BlockView,
  type CardMove,
  type CardPlace,
  type CardView,
  type CatalogView,
  errorText,
  FromMap,
  type FunctionCategory,
  type FunctionKind,
  type FunctionPlace,
  type FunctionView,
  type MapInfo,
  type ParameterChoices,
  type ParameterView,
  part,
  type TreeItem,
  type TriggerItemKind,
  type TriggerOptions,
  type TriggerTree,
  type TriggerView,
  type VariableInput,
} from "../bridge/index.ts";
import { type MenuItem, type MenuPlace, type Shell, sendTyped, t } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { isScript, nameOf, type ScriptEditor } from "../scripts/index.ts";
import { FunctionDrag } from "./drag.svelte.ts";
import { blockPlace, FunctionActions } from "./functionActions.ts";
import { functionWith, parametersOf } from "./functions.ts";
import type { View } from "./layout.ts";
import { listNames } from "./looks.ts";
import { actedOn, type TreeRow, treeRows, type Zone } from "./tree.ts";
import { ChosenVariable } from "./variable.svelte.ts";

const messages = part("triggers");

/** The kinds of function that a trigger has lists of. */
export type ListKind = Exclude<FunctionKind, "call">;

/** The place that the user asked for a function at. The functions it names go by their ids, as others can come before them. */
export type AskedGoal = {
  trigger: number;
  /** The function in whose block it goes; null for the trigger's own list. */
  parent: number | null;
  branch: number;
  /** The function that it takes the place of; null for none. */
  changes: number | null;
};

/** Where the function picked on the shelf goes. */
export type Goal = {
  trigger: number;
  /** What the shelf calls the place, or the function that is changed. */
  name: string;
  place: FunctionPlace;
  /** The path of the function that it takes the place of; null for none. */
  changes: string | null;
};

/** The parameter that is open, with what it is in. */
export type OpenParameter = {
  trigger: number;
  /** The parameter itself. */
  held: ParameterView;
  /** The function it is one of. */
  function: FunctionView;
  /** The function on the card and the parameters around it, the outermost first. */
  around: { name: string; path: string }[];
};

/** An item that the user asked to delete. */
export type Deleting = {
  item: TreeItem;
  /** The triggers it would take a value away from that the script needs. */
  emptied: string[];
};

/** What the shelf shows: the functions of a kind that a category and the text typed find, and the one chosen. */
class Offer {
  kind = $state<ListKind>("action");
  category = $state("");
  text = $state("");
  name = $state("");
}

/** What the page keeps of one map while it is open. It has no `$derived`, which would end with the page that read it first. */
class Here {
  /** The item selected and the category it is in, which stays when the item goes; null until one is. */
  selected = $state.raw<{ id: number; category: number | null } | null>(null);
  /** Where the user is. The one selection shows strong there and faint on the other side. */
  zone = $state.raw<Zone>("tree");
  /** Whether the trigger selected has the whole stage. */
  full = $state(false);
  /** What the tree is filtered by. */
  filter = $state("");
  /** The categories the user opened or closed. The others are as World Editor has them. */
  toggled = $state<Record<number, boolean>>({});
  /** The triggers whose comment has a box though there is none yet. */
  commenting = $state<Record<number, boolean>>({});
  /** The blocks of functions the user closed, each by the function's id and its own number: `12 1`. */
  closed = $state<Record<string, boolean>>({});
  readonly offer = new Offer();
  /** Where the user asked for a function; null for at the end of the trigger selected. */
  goal = $state.raw<AskedGoal | null>(null);
  /** The parameter that is open: the function on the card, by its id, and the path from there. Null for none. */
  parameter = $state.raw<{ trigger: number; function: number; path: string } | null>(null);
  /** The item it asks whether to delete. */
  deleting = $state.raw<Deleting | null>(null);
  menu = $state.raw<{ items: MenuItem[]; at: MenuPlace } | null>(null);
  /** The item whose name is in a box to change, in its row or on its card, which clicking away does not change. */
  renaming = $state.raw<{ id: number; zone: Zone } | null>(null);
  /** The kind of the function copied last, which the core keeps with the map. */
  copied = $state.raw<{ map: MapInfo; kind: FunctionKind } | null>(null);
  /** Cards that were moved or folded, until the core's answer has them so. */
  moved = $state.raw<Map<number, CardPlace> | null>(null);
  /** A card the grid is to bring into view. */
  flyTo = $state.raw<number | null>(null);
  /** The id of a function that the grid is to bring into view on its card. */
  reveals = $state.raw<number | null>(null);
  /** How the grid of each category was left. */
  readonly views = new Map<number, { view: View; columns: number }>();
}

/** The category whose grid shows, with its cards. */
export type Shown = { category: number; cards: CardView[] };

/** The trigger editor: the map's triggers in a tree, and a category's cards on a grid. */
export class TriggerEditor {
  readonly lists: ObjectLists;
  readonly functions = new FunctionActions(this);
  readonly variable = new ChosenVariable(this);
  /** Dragging a function, from a card or from the shelf. */
  readonly drag = new FunctionDrag(this);
  /** Whether the user asked to pick a function, until the shelf has the cursor in its box. */
  asksFunction = $state(false);
  /** Whether the user asked for a value, until the inspector has the cursor in its box. */
  asksValue = $state(false);
  readonly #shell: Shell;
  readonly #scripts: ScriptEditor;
  readonly #catalogs: FromMap<object, CatalogView>;
  readonly #cards: FromMap<{ category: number }, CardView[]>;
  readonly #choices: FromMap<{ trigger: number; path: string }, ParameterChoices>;
  #last: Shown | null = null;
  #lastOpened: TriggerView | null = null;

  readonly #path = $derived.by(() => this.#shell.map?.info.path);

  /** What the user has open and selected here. Another map starts anew. */
  readonly here: Here = $derived.by(() => {
    void this.#path;
    return new Here();
  });

  /** The game's functions; null until they are there. */
  readonly catalog: CatalogView | null = $derived.by(() => this.#catalogs.get({}));

  /** The icon of each category of functions. */
  readonly icons: ReadonlyMap<string, string> = $derived.by(
    () => new Map(this.catalog?.categories.map(({ key, icon }) => [key, icon])),
  );

  readonly #titles: ReadonlyMap<string, string> = $derived.by(
    () => new Map(this.catalog?.functions.map((each) => [`${each.kind} ${each.name}`, each.title])),
  );

  /** The item selected. When it is gone it is its category, else the map itself, as at first. Null until the tree is there. */
  readonly item: TreeItem | null = $derived.by(() => {
    const { selected } = this.here;
    const { items } = this.#scripts;
    const [root] = items.values();
    return items.get(selected?.id ?? -1) ?? items.get(selected?.category ?? -1) ?? root ?? null;
  });

  /** The category whose grid shows: the one selected, or the one the item selected is in. Null for the map's own script. */
  readonly category: number | null = $derived.by(() => {
    const { item } = this;
    if (!item || item.kind === "root") return null;
    return item.kind === "category" ? item.id : item.parent;
  });

  /** That category's cards. Until they are there it is the grid before, so the page does not blink. */
  readonly shown: Shown | null = $derived.by(() => {
    const { category } = this;
    if (category === null) {
      this.#last = null;
      return null;
    }
    const cards = this.#cards.get({ category });
    if (cards) this.#last = { category, cards: withPlaces(cards, this.here.moved) };
    return this.#last;
  });

  /** The trigger that has the whole stage; null for none. Until its card is there it is the one before. */
  readonly opened: TriggerView | null = $derived.by(() => {
    const full = this.here.full && this.item?.kind === "trigger";
    this.#lastOpened = full ? (this.triggerOf(this.item.id) ?? this.#lastOpened) : null;
    return this.#lastOpened;
  });

  /** The rows of the tree. */
  readonly rows: TreeRow[] = $derived.by(() =>
    treeRows(this.tree?.items ?? [], this.isOpen, this.here.filter),
  );

  /** Where the function picked on the shelf goes; null while nothing takes one. */
  readonly goal: Goal | null = $derived.by(() => {
    const trigger = this.trigger && this.triggerOf(this.trigger.id);
    if (!trigger) return null;
    const { id, name } = trigger;
    const { goal: asked, offer } = this.here;
    const last = { trigger: id, place: {}, changes: null };
    if (asked?.trigger !== id) return { ...last, name: crumbs(name, listNames[offer.kind]) };
    const changed = functionWith(trigger, asked.changes ?? -1);
    if (changed) return { ...last, name: crumbs(name, changed.title), changes: changed.path };
    const parent = functionWith(trigger, asked.parent ?? -1);
    const block = parent?.blocks.find(({ branch }) => branch === asked.branch);
    if (!parent || !block) return { ...last, name: crumbs(name, listNames[offer.kind]) };
    return {
      ...last,
      name: crumbs(name, parent.title, block.title),
      place: blockPlace(parent, block),
    };
  });

  /**
   * The parameter that is open, or the one around it when an undo took the function away that it was one of. Null for none: it
   * goes with its function.
   */
  readonly parameter: OpenParameter | null = $derived.by(() => {
    const open = this.here.parameter;
    const trigger = this.triggerOf(open?.trigger ?? -1);
    const function_ = trigger && functionWith(trigger, open?.function ?? -1);
    if (!open || !function_ || this.item?.id !== trigger.id) return null;
    return openIn(trigger.id, function_, open.path);
  });

  constructor(shell: Shell, lists: ObjectLists, scripts: ScriptEditor) {
    this.#shell = shell;
    this.lists = lists;
    this.#scripts = scripts;
    this.#catalogs = new FromMap(shell, [], () => messages.catalog());
    // The sentences have the names of objects, and of what is on the map.
    const parts = ["triggers", "objects", "terrain"];
    this.#cards = new FromMap(shell, parts, messages.cards);
    this.#choices = new FromMap(shell, parts, messages.choices);
  }

  get tree(): TriggerTree | null {
    return this.#scripts.tree;
  }

  /** Whether the triggers cannot be edited; the tree says why. */
  get readOnly(): boolean {
    return this.tree?.problem !== null;
  }

  /** Why the triggers cannot be shown; "" when they can. */
  get problem(): string {
    const { category } = this;
    const cards = category === null ? "" : this.#cards.problem({ category });
    return this.#scripts.problem || this.#catalogs.problem({}) || cards;
  }

  readonly isOpen = (item: TreeItem): boolean => this.here.toggled[item.id] ?? item.expanded;

  itemOf(id: number): TreeItem | undefined {
    return this.#scripts.items.get(id);
  }

  /** A card of the grid that shows; undefined when it has none of the item. */
  cardOf(id: number): CardView | undefined {
    return this.shown?.cards.find((card) => card.id === id);
  }

  /** A trigger of the grid that shows; null when it has none. */
  triggerOf(id: number): TriggerView | null {
    return this.cardOf(id)?.trigger ?? null;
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

  /** Why the core cannot say what it can be set to; "" when it can. */
  choicesProblem(trigger: number, path: string): string {
    return this.#choices.problem({ trigger, path });
  }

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
      await Promise.all([this.#scripts.caughtUp(), cards]);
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

  /**
   * Selects an item, and opens the categories it is in. With `fly` the grid goes to its card. While a trigger has the whole
   * stage, another one that is selected gets it, and for anything else the grid comes back.
   */
  readonly select = (id: number, fly = false): void =>
    this.#show(id, fly, this.here.full && this.item?.kind === "trigger");

  /** Opens an item: a trigger over the whole stage, a script in the script editor, and of the others the grid shows them. */
  readonly open = (id: number): void => {
    const item = this.itemOf(id);
    if (!item) return;
    if (isScript(item)) this.openScript(id);
    // The grid comes back as it was left, but at the card for one that was opened from the tree.
    else this.#show(id, item.kind !== "trigger" || this.here.zone === "tree", true);
  };

  /** Goes back to the grid from the trigger that has the whole stage. */
  readonly showGrid = (): void => {
    if (this.opened) this.#show(this.opened.id, false, false);
  };

  #show(id: number, fly: boolean, full: boolean): void {
    const item = this.itemOf(id);
    if (!item) return;
    const { here } = this;
    // What is typed is for the trigger that shows still.
    if (here.full) sendTyped();
    if (id !== here.selected?.id) this.#leave();
    here.full = full && item.kind === "trigger";
    here.selected = { id, category: item.kind === "category" ? id : item.parent };
    let around = this.itemOf(item.parent ?? -1);
    while (around && around.kind !== "root") {
      here.toggled[around.id] = true;
      around = this.itemOf(around.parent ?? -1);
    }
    if (fly && this.category !== id) here.flyTo = id;
    this.#visit(here.full ? item : (this.itemOf(this.category ?? -1) ?? item));
  }

  /** What the stage shows is a place to go back to: a trigger, the grid of a category, or the map's own script. */
  #visit(shown: TreeItem): void {
    const { id, kind } = shown;
    this.#shell.visit({
      key: `triggers:${id}`,
      name: () => nameOf(this.itemOf(id) ?? shown),
      note: "",
      // A grid comes back with the card that is selected on it.
      show: () => {
        const selected = this.category === id ? (this.item?.id ?? id) : id;
        this.#show(selected, false, kind === "trigger");
      },
    });
  }

  /** What was open of the item selected, or asked for in it, is not when the user comes back to it. */
  #leave(): void {
    this.here.goal = null;
    this.here.parameter = null;
    this.asksValue = false;
  }

  /** Lets go of the card selected: the category that shows is selected then. */
  readonly letGo = (): void => {
    const category = this.itemOf(this.category ?? -1);
    if (category?.kind === "category") this.select(category.id);
  };

  toggle(item: TreeItem): void {
    this.here.toggled[item.id] = !this.isOpen(item);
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

  /** What a rename or a delete acts on, where the user is; null for nothing. */
  get acted(): TreeItem | null {
    return this.readOnly ? null : actedOn(this.item, this.here.zone, this.category);
  }

  /** The trigger selected, which a new event, condition or action goes to; null for none that takes them. */
  get trigger(): TreeItem | null {
    return this.item?.kind === "trigger" && !this.readOnly ? this.item : null;
  }

  /** The trigger or script selected when it has such a switch, as its card shows; null for none. */
  switchable(option: "enabled" | "initiallyOn"): TriggerView | null {
    const trigger = this.item && !this.readOnly ? this.triggerOf(this.item.id) : null;
    if (!trigger || trigger.kind === "comment") return null;
    return option === "initiallyOn" && trigger.kind === "script" ? null : trigger;
  }

  // The tree's items.

  /** Makes a new item in the category selected, or beside the item selected, and selects it. */
  readonly add = async (kind: TriggerItemKind): Promise<void> => {
    const { item } = this;
    if (!item) return;
    const holds = item.kind === "category" || item.kind === "root";
    const parent = holds ? item.id : (item.parent ?? 0);
    const making =
      kind === "variable"
        ? messages.addVariable({ parent, variable: this.#newVariable() })
        : messages.add({ kind, parent });
    const adding = making.then(this.#anew);
    if (await this.edit(adding)) this.select(await adding, true);
  };

  /** Lets go of what is kept here of an item that was deleted: the core gives its id to a new one. */
  readonly #anew = (id: number): number => {
    const { toggled, commenting, views } = this.here;
    delete toggled[id];
    delete commenting[id];
    views.delete(id);
    return id;
  };

  /** A whole number, with the first free name. */
  #newVariable(): VariableInput {
    const items = this.tree?.items ?? [];
    const taken = new Set(items.map(({ name }) => name.toLowerCase()));
    let number = 1;
    const name = () => `Variable_${String(number).padStart(3, "0")}`;
    while (taken.has(name().toLowerCase())) number++;
    return { name: name(), type: "integer", isArray: false, size: 1, initial: "" };
  }

  /** Has the name of an item typed, where the user is. The tree shows it then, whatever was closed or filtered out. */
  startRename(item: TreeItem): void {
    const { here } = this;
    if (here.zone === "tree") {
      this.select(item.id);
      if (!this.rows.some((row) => row.item.id === item.id)) here.filter = "";
    }
    here.renaming = { id: item.id, zone: here.zone };
  }

  /** Gives the item renamed the name typed; null when the user gave it up. */
  async renamed(id: number, name: string | null): Promise<void> {
    if (this.here.renaming?.id !== id) return;
    this.here.renaming = null;
    const typed = name?.trim();
    if (typed && typed !== this.itemOf(id)?.name)
      await this.edit(messages.rename({ id, name: typed }));
  }

  async askDelete(item: TreeItem): Promise<void> {
    const { here } = this;
    try {
      const emptied = await messages.emptiedByDelete({ id: item.id });
      here.deleting = { item, emptied };
    } catch (error) {
      this.warn(errorText(error));
    }
  }

  async delete({ id }: TreeItem): Promise<void> {
    this.here.deleting = null;
    await this.edit(messages.delete({ id }));
  }

  /** Moves an item to a place of a category, which opens. */
  async move(id: number, parent: number, index: number): Promise<void> {
    this.here.toggled[parent] = true;
    await this.edit(messages.move({ id, parent, index }));
  }

  /** Opens a script in the script editor. */
  readonly openScript = (id: number): void => this.#scripts.open(id);

  setOptions(id: number, options: TriggerOptions): Promise<boolean> {
    return this.edit(messages.setOptions({ id, options }));
  }

  setCode(id: number, code: string): Promise<boolean> {
    return this.edit(messages.setCode({ id, code }));
  }

  /** Changes the map's own script, or the comment on it. */
  setHeader(change: { comment?: string; code?: string }): Promise<boolean> {
    return this.edit(messages.setHeader(change));
  }

  // The cards' places.

  readonly movedCards = (places: CardMove[]): Promise<void> =>
    this.#place(places, null, messages.setPlaces({ places }));

  /** Folds or unfolds a card. The others keep the places they are at. */
  readonly fold = (id: number, folded: boolean, places: CardMove[]): Promise<void> =>
    this.#place(places, { id, folded }, messages.setFolded({ id, folded, places }));

  // The cards stand where they were put at once: on a large grid the core's answer takes a moment.
  async #place(
    places: CardMove[],
    fold: { id: number; folded: boolean } | null,
    sent: Promise<unknown>,
  ): Promise<void> {
    const { here } = this;
    const folded = (id: number) =>
      fold?.id === id ? fold.folded : (this.cardOf(id)?.place?.folded ?? false);
    const moved = new Map(places.map(({ id, x, y }) => [id, { x, y, folded: folded(id) }]));
    here.moved = moved;
    await this.edit(sent);
    if (here.moved === moved) here.moved = null;
  }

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

  get pick(): Shell["pick"] {
    return this.#shell.pick;
  }

  /** Brings the shelf back when it is folded away, with the cursor in its box. */
  askFunction(): void {
    this.#shell.unfold("shelf");
    this.asksFunction = true;
  }

  /** Brings the inspector back when it is folded away, with the cursor in its first value. */
  askValue(): void {
    this.#shell.unfold("inspector");
    this.asksValue = true;
  }

  /** The first key of a command, as a menu shows it. */
  keyOf(command: string): string {
    return this.#shell.keyOf(command);
  }
}

const crumbs = (...names: string[]) => names.join(" › ");

/** The innermost parameter that a function still has on the way along a path, which starts after the function's own. */
function openIn(trigger: number, function_: FunctionView, path: string): OpenParameter | null {
  const around = [{ name: function_.title, path: "" }];
  let open: OpenParameter | null = null;
  let at = function_.path;
  let [holder, parameters] = [function_, parametersOf(function_)];
  for (const step of path.split("/")) {
    at = `${at}/${step}`;
    const held = parameters.find((each) => each.path === at);
    if (!held) break;
    open = { trigger, held, function: holder, around: [...around] };
    around.push({ name: held.name || t("triggers.parameter.index"), path: at });
    if (held.function) [holder, parameters] = [held.function, parametersOf(held.function)];
    else parameters = held.index ? [held.index] : [];
  }
  return open;
}

function withPlaces(cards: CardView[], moved: Map<number, CardPlace> | null): CardView[] {
  if (!moved) return cards;
  return cards.map((card) => {
    const place = moved.get(card.id);
    return place ? { ...card, place } : card;
  });
}
