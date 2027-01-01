/** Dragging a row of one of the Campaign Editor's lists to another place in it. */

// The browser wants something to carry. As text, any box under the mouse would take it.
const carried = "application/x-moonwell-campaign-row";

export class RowDrag {
  readonly #count: () => number;
  readonly #move: (to: number) => void;
  #from: number | null = null;
  /** The row that the one dragged would come before; null while none is. */
  #drop = $state<number | null>(null);

  /**
   * @param count How many rows the list has.
   * @param move Moves the row that is chosen to another place.
   */
  constructor(count: () => number, move: (to: number) => void) {
    this.#count = count;
    this.#move = move;
  }

  start(event: DragEvent, row: number): void {
    this.#from = row;
    if (!event.dataTransfer) return;
    event.dataTransfer.setData(carried, "");
    event.dataTransfer.effectAllowed = "move";
  }

  /** The mouse is over a row: the one dragged would come before or after it. */
  readonly over = (event: DragEvent, row: number): void => {
    const { top, height } = (event.currentTarget as HTMLElement).getBoundingClientRect();
    this.#to(event, event.clientY - top < height / 2 ? row : row + 1);
  };

  /** The mouse is over the list itself: the room under the last row is the place at the end. */
  readonly overList = (event: DragEvent): void => {
    if (event.target === event.currentTarget) this.#to(event, this.#count());
  };

  readonly leave = (event: DragEvent): void => {
    const list = event.currentTarget as HTMLElement;
    if (!list.contains(event.relatedTarget as Node | null)) this.#drop = null;
  };

  readonly end = (): void => {
    this.#from = null;
    this.#drop = null;
  };

  readonly drop = (event: DragEvent): void => {
    const [from, before] = [this.#from, this.#drop];
    if (from === null) return;
    event.preventDefault();
    this.end();
    if (before === null) return;
    const to = before > from ? before - 1 : before;
    if (to !== from) this.#move(to);
  };

  /** The line that shows on a row where the one dragged would go. */
  lineAt(row: number): string {
    if (this.#drop === row) return "shadow-[inset_0_2px_0_var(--accent-normal)]";
    const isAfter = this.#drop === this.#count() && row === this.#count() - 1;
    return isAfter ? "shadow-[inset_0_-2px_0_var(--accent-normal)]" : "";
  }

  #to(event: DragEvent, place: number): void {
    if (this.#from === null) return;
    event.preventDefault();
    this.#drop = place;
  }
}
