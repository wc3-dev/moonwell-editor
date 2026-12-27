import type {
  BlockView,
  FunctionEntry,
  FunctionKind,
  FunctionPlace,
  FunctionView,
  TreeItem,
  TriggerView,
} from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { blockPlace } from "./functionActions.ts";
import { spotOf } from "./functions.ts";
import { type DropPlace, dropPlaceAt, type TreeDrop, treeDrop } from "./tree.ts";

/** How long a drag rests on a closed category before it opens, in milliseconds. */
const restsFor = 600;

/** Starts the browser's own drag, which wants something to carry. */
function carry({ dataTransfer }: DragEvent, text: string, effect: "move" | "copy" = "move"): void {
  if (!dataTransfer) return;
  dataTransfer.setData("text/plain", text);
  dataTransfer.effectAllowed = effect;
}

/** How far down an element a drag is, and how tall the element is. */
function heightIn({ clientY, currentTarget }: DragEvent): { y: number; height: number } {
  const { top, height } = (currentTarget as HTMLElement).getBoundingClientRect();
  return { y: clientY - top, height };
}

/** Dragging the rows of the tree. */
export class TreeDrag {
  /** The row that would take the one dragged, and where; null for none. */
  at = $state.raw<{ id: number; place: DropPlace } | null>(null);
  readonly #editor: TriggerEditor;
  #dragged: TreeItem | null = null;
  #opening: ReturnType<typeof setTimeout> | undefined;

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  start(event: DragEvent, item: TreeItem): void {
    this.#dragged = item;
    carry(event, item.name);
  }

  over(event: DragEvent, item: TreeItem): void {
    const { y, height } = heightIn(event);
    const place = dropPlaceAt(y, height, item.kind === "category" || item.kind === "root");
    if (!this.#dropOn(item, place)) {
      this.left();
      return;
    }
    event.preventDefault();
    if (this.at?.id === item.id && this.at.place === place) return;
    this.left();
    this.at = { id: item.id, place };
    const { here, isOpen } = this.#editor;
    if (place === "inside" && item.kind === "category" && !isOpen(item)) {
      this.#opening = setTimeout(() => {
        here.toggled[item.id] = true;
      }, restsFor);
    }
  }

  readonly left = (): void => {
    clearTimeout(this.#opening);
    this.at = null;
  };

  drop(event: DragEvent, item: TreeItem): void {
    event.preventDefault();
    const dragged = this.#dragged;
    const to = this.at?.id === item.id ? this.#dropOn(item, this.at.place) : null;
    this.end();
    if (dragged && to) void this.#editor.items.move(dragged.id, to.parent, to.index);
  }

  readonly end = (): void => {
    this.#dragged = null;
    this.left();
  };

  #dropOn(item: TreeItem, place: DropPlace): TreeDrop | null {
    const { tree, isOpen } = this.#editor;
    if (!this.#dragged || !tree) return null;
    return treeDrop(tree.items, this.#dragged, item, place, isOpen);
  }
}

/**
 * Dragging a function to a place on the cards: one from a card, within its trigger or to another one, or a new one from the
 * shelf. A drag event goes from the innermost
 * place under the mouse outwards, and the first that takes the function has it.
 */
export class FunctionDrag {
  readonly #editor: TriggerEditor;
  /** With where it is now, which a new one is not. */
  #dragged: {
    kind: FunctionKind;
    name: string;
    from: { trigger: number; path: string } | null;
  } | null = null;
  #to = $state.raw<{ trigger: number; mark: string; place: FunctionPlace } | null>(null);

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  /**
   * Whether the function dragged would go to a place of a trigger: `0/c1 before` or `0/c1 after` a function, in a block of one
   * (`0 block 2`), or last in a list of the trigger's own (`action`).
   */
  goesTo(trigger: number, mark: string): boolean {
    return this.#to?.trigger === trigger && this.#to.mark === mark;
  }

  start(event: DragEvent, trigger: number, function_: FunctionView): void {
    const { kind, name, path, title } = function_;
    this.#dragged = { kind, name, from: { trigger, path } };
    carry(event, title);
  }

  /** Starts with one of the game's functions, which is made where it goes. */
  startNew(event: DragEvent, { kind, name, title }: FunctionEntry): void {
    this.#dragged = { kind, name, from: null };
    carry(event, title, "copy");
  }

  /** Over a function's card: before it in the upper half, after it in the lower one. */
  overFunction(event: DragEvent, trigger: TriggerView, target: FunctionView): void {
    if (this.#isDragged(trigger.id, target.path)) {
      // On itself, or something in it, it stays where it is.
      event.stopPropagation();
      this.left();
      return;
    }
    if (!this.#fits(event, trigger.id, target.kind, target.path)) return;
    const spot = spotOf(trigger, target.path);
    if (!spot) return;
    const { parent, branch, list, index } = spot;
    const { y, height } = heightIn(event);
    const after = y > height / 2;
    const at = list.findIndex(({ path }) => this.#isDragged(trigger.id, path));
    const goes = index + (after ? 1 : 0);
    const place = { parent, branch, index: at >= 0 && at < goes ? goes - 1 : goes };
    this.#take(event, trigger.id, `${target.path} ${after ? "after" : "before"}`, place);
  }

  /** Over the title of a block. */
  overBlock(event: DragEvent, trigger: number, parent: FunctionView, block: BlockView): void {
    if (!this.#fits(event, trigger, block.kind, parent.path)) return;
    this.#take(event, trigger, `${parent.path} block ${block.branch}`, blockPlace(parent, block));
  }

  /** Over a trigger's own list of a kind. */
  overList(event: DragEvent, trigger: number, kind: FunctionKind): void {
    if (this.#fits(event, trigger, kind, "")) this.#take(event, trigger, kind, {});
  }

  /** Over the grid, when nothing on it took the function. */
  overGrid(event: DragEvent): void {
    if (!event.defaultPrevented) this.left();
  }

  readonly left = (): void => {
    this.#to = null;
  };

  readonly drop = (event: DragEvent): void => {
    event.preventDefault();
    const [dragged, to] = [this.#dragged, this.#to];
    this.end();
    if (!dragged || !to) return;
    const { kind, name, from } = dragged;
    const { functions } = this.#editor;
    if (from) void functions.move(from.trigger, from.path, to.trigger, to.place);
    else void functions.add(to.trigger, kind, name, to.place);
  };

  readonly end = (): void => {
    this.#dragged = null;
    this.left();
  };

  #isDragged(trigger: number, path: string): boolean {
    const from = this.#dragged?.from;
    return from?.trigger === trigger && from.path === path;
  }

  /** Whether a place takes the function dragged: nothing inside took it, it is of its kind, and it is not in the function. */
  #fits(event: DragEvent, trigger: number, kind: FunctionKind, path: string): boolean {
    const dragged = this.#dragged;
    if (event.defaultPrevented || dragged?.kind !== kind) return false;
    const { from } = dragged;
    return from?.trigger !== trigger || !`${path}/`.startsWith(`${from.path}/`);
  }

  #take(event: DragEvent, trigger: number, mark: string, place: FunctionPlace): void {
    event.preventDefault();
    if (!this.goesTo(trigger, mark)) this.#to = { trigger, mark, place };
  }
}
