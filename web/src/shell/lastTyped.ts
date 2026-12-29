import { leftKeys } from "./keys.ts";

/** A box, and the text that was in it. */
type Had = { box: EventTarget; text: string | null };

const hadBy = (box: EventTarget): Had => ({
  box,
  text:
    box instanceof HTMLInputElement || box instanceof HTMLTextAreaElement
      ? box.value
      : (box as HTMLElement).textContent,
});

const isSame = (one: Had | null, other: Had): boolean =>
  one?.box === other.box && one.text === other.text;

/**
 * Whether typing in a box is the last thing the user did. Only then is an undo the box's own. The browser has one list of what was
 * typed for the whole page, and what it takes back of it is never what the page wrote into the box itself, or did with what was
 * typed: when it finds nothing of this box it goes on with another, and takes the cursor there.
 */
export class LastTyped {
  /** The box, and the text in it since. */
  #last: Had | null = null;
  /** What was in the box before anything was typed there since the user did something else. */
  #before: Had | null = null;
  /** The box that the browser took something back in last, which it can bring again. */
  #undone: Had | null = null;

  /** What `#last` was when Enter was pressed. */
  #entered: Had | null = null;

  /** Something is about to be typed in a box. */
  readonly types = ({ target, inputType }: InputEvent): void => {
    if (["insertLineBreak", "insertParagraph"].includes(inputType)) this.#last ??= this.#entered;
    if (target && !this.isIn(target)) this.#before = hadBy(target);
  };

  /** The user typed in a box, or the browser took something back there. */
  readonly typed = (event: Event): void => {
    const { target } = event;
    if (!target) return;
    const had = hadBy(target);
    const how = event instanceof InputEvent ? event.inputType : "";
    this.#undone = how.startsWith("history") ? had : null;
    // All that was typed is taken back.
    this.#last = how === "historyUndo" && isSame(this.#before, had) ? null : had;
  };

  /** The user pressed the mouse somewhere. In the box that only moves the cursor. */
  readonly pressed = ({ target }: Event): void => {
    if (target !== this.#last?.box) this.forget();
  };

  /** The user did something else, such as to have a command run or what was typed sent, or something else has the focus. */
  readonly forget = (): void => {
    this.#last = null;
    this.#undone = null;
    this.#entered = null;
  };

  /** The user pressed Enter, which sends what was typed. In a text it starts a line, which is typed right after. */
  readonly entered = (): void => {
    const last = this.#last;
    this.forget();
    this.#entered = last;
  };

  /** Whether an undo or a redo is the box's. What takes every key it gets has its own. */
  isIn(box: EventTarget | null): boolean {
    return leftKeys(box) !== null || (box !== null && isSame(this.#last, hadBy(box)));
  }

  /** Whether the browser can bring again what it took back last in a box. */
  canRedo(box: EventTarget | null): boolean {
    return this.isIn(box) || (box !== null && isSame(this.#undone, hadBy(box)));
  }
}
