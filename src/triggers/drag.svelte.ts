import type {
  BlockView,
  FunctionKind,
  FunctionPlace,
  FunctionView,
  TreeItem,
  TriggerView,
} from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { blockPlace } from "./functionActions.ts";
import { holds, placeBeside, spotOf } from "./functions.ts";
import { type DropPlace, dropPlaceAt, type TreeDrop, treeDrop } from "./tree.ts";

/** How long a drag rests on a closed category before it opens, in milliseconds. */
const restsFor = 600;

/** Starts the browser's own drag, which wants something to carry. As text, any box under the mouse would take it. */
function carry({ dataTransfer }: DragEvent): void {
  if (!dataTransfer) return;
  dataTransfer.setData("application/x-moonwell-trigger", "");
  dataTransfer.effectAllowed = "move";
}

/** How far down an element a drag is, and how tall the element is. */
function heightIn({ clientY, currentTarget }: DragEvent): { y: number; height: number } {
  const { top, height } = (currentTarget as HTMLElement).getBoundingClientRect();
  return { y: clientY - top, height };
}

/** Dragging the rows of the tree. */
export class TreeDrag {
  /** The row that the one dragged is over, when it takes it, and how that shows there; null for none. */
  at = $state.raw<{ id: number; shows: DropPlace } | null>(null);
  readonly #editor: TriggerEditor;
  #dragged: TreeItem | null = null;
  #to: TreeDrop | null = null;
  #opening: ReturnType<typeof setTimeout> | undefined;

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  start(event: DragEvent, item: TreeItem): void {
    this.#dragged = item;
    carry(event);
  }

  over(event: DragEvent, item: TreeItem): void {
    const { y, height } = heightIn(event);
    const place = dropPlaceAt(y, height, item.kind === "category" || item.kind === "root");
    const to = this.#dropOn(item, place);
    if (!to) {
      this.left();
      return;
    }
    event.preventDefault();
    const { shows } = to;
    const isThere = this.at?.id === item.id && this.at.shows === shows;
    if (!isThere) this.left();
    this.#to = to;
    if (isThere) return;
    this.at = { id: item.id, shows };
    const { here, isOpen } = this.#editor;
    if (shows === "inside" && item.kind === "category" && !isOpen(item)) {
      this.#opening = setTimeout(() => {
        here.toggled[item.id] = true;
      }, restsFor);
    }
  }

  readonly left = (): void => {
    clearTimeout(this.#opening);
    this.#to = null;
    this.at = null;
  };

  drop(event: DragEvent, item: TreeItem): void {
    event.preventDefault();
    const dragged = this.#dragged;
    const to = this.at?.id === item.id ? this.#to : null;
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
 * Dragging a function from its card to another place, within its trigger or in another one. A drag event goes from the innermost
 * place under the mouse outwards, and the first that takes the function has it.
 */
export class FunctionDrag {
  readonly #editor: TriggerEditor;
  /** With the trigger it is in. */
  #dragged: { trigger: number; function: FunctionView } | null = null;
  #to = $state.raw<{ trigger: number; mark: string; place: FunctionPlace } | null>(null);

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  /**
   * Whether the function dragged would go to a place of a trigger: `#12 before` or `#12 after` a function, in a block of one
   * (`#12 block 2`), or last in a list of the trigger's own (`action`).
   */
  goesTo(trigger: number, mark: string): boolean {
    return this.#to?.trigger === trigger && this.#to.mark === mark;
  }

  start(event: DragEvent, trigger: number, function_: FunctionView): void {
    this.#dragged = { trigger, function: function_ };
    carry(event);
  }

  /** Over a function's card: before it in the upper half, after it in the lower one. */
  overFunction(event: DragEvent, trigger: TriggerView, target: FunctionView): void {
    const dragged = this.#dragged;
    if (dragged?.trigger === trigger.id && dragged.function.path === target.path) {
      // On itself, or something in it, it stays where it is.
      event.stopPropagation();
      this.left();
      return;
    }
    if (!this.#fits(event, trigger.id, target.kind, target.path)) return;
    const spot = spotOf(trigger, target.path);
    if (!spot) return;
    const { y, height } = heightIn(event);
    const after = y > height / 2;
    const mark = `${target.path} ${after ? "after" : "before"}`;
    this.#take(event, trigger.id, mark, placeBeside(spot, after));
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
    const { trigger, function: function_ } = dragged;
    void this.#editor.functions.move(trigger, function_.path, to.trigger, to.place);
  };

  readonly end = (): void => {
    this.#dragged = null;
    this.left();
  };

  /** Whether a place takes the function dragged: nothing inside took it, it is of its kind, and it is not in the function. */
  #fits(event: DragEvent, trigger: number, kind: FunctionKind, path: string): boolean {
    const dragged = this.#dragged;
    if (event.defaultPrevented || dragged?.function.kind !== kind) return false;
    return dragged.trigger !== trigger || !holds(dragged.function, path);
  }

  #take(event: DragEvent, trigger: number, mark: string, place: FunctionPlace): void {
    event.preventDefault();
    if (!this.goesTo(trigger, mark)) this.#to = { trigger, mark, place };
  }
}
