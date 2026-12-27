import { leftKeys } from "./keys.ts";

const textOf = (box: EventTarget): string | null =>
  box instanceof HTMLInputElement || box instanceof HTMLTextAreaElement
    ? box.value
    : (box as HTMLElement).textContent;

/**
 * Whether typing in a box is the last thing the user did. Only then is an undo the box's own. The browser has one list of what was
 * typed for the whole page, and what it takes back of it is never what the page wrote into the box itself, or did with what was
 * typed: when it finds nothing of this box it goes on with another, and takes the cursor there.
 */
export class LastTyped {
  /** The box, and the text in it since. */
  #last: { box: EventTarget; text: string | null } | null = null;
  /** What was in the box with the cursor before anything was typed there. */
  #before: { box: EventTarget; text: string | null } | null = null;

  /** The cursor has come into a box, or something else has the focus. */
  readonly focused = ({ target }: FocusEvent): void => {
    this.forget();
    this.#before = target && { box: target, text: textOf(target) };
  };

  /** The user typed in a box, or the browser took something back there. */
  readonly typed = (event: Event): void => {
    const { target } = event;
    if (!target) return;
    const text = textOf(target);
    const { box, text: first } = this.#before ?? {};
    // All that was typed is taken back.
    const isUndo = event instanceof InputEvent && event.inputType === "historyUndo";
    const nothingLeft = isUndo && box === target && text === first;
    this.#last = nothingLeft ? null : { box: target, text };
  };

  /** The user pressed the mouse somewhere. In the box that only moves the cursor. */
  readonly pressed = ({ target }: Event): void => {
    if (target !== this.#last?.box) this.forget();
  };

  /** The user did something else, such as to have a command run or what was typed sent. */
  forget(): void {
    this.#last = null;
  }

  /** Whether an undo or a redo is the box's. What takes every key it gets has its own. */
  isIn(box: EventTarget | null): boolean {
    if (leftKeys(box) !== null) return true;
    return box !== null && this.#last?.box === box && this.#last.text === textOf(box);
  }
}
