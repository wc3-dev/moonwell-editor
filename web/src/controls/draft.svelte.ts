import { onDestroy, untrack } from "svelte";
import { typing } from "./typing.ts";
import { Underway } from "./underway.svelte.ts";

type Box = {
  /** What the box shows when nothing is typed. */
  value: () => string;
  /** Sends what was typed. True once the value is there, false when it was refused. */
  send: (typed: string) => Promise<boolean>;
  /** What was typed is gone without being sent, and with it what was wrong with it. */
  dropped: () => void;
};

/**
 * What is typed into a box and not sent yet. Enter or leaving the box sends it, and Esc puts the value back. What is refused
 * stays in the box, to be mended. Made while its component starts, and it goes with it.
 */
export class Draft {
  /** What was typed; null when the box shows its value. */
  text = $state<string | null>(null);
  readonly #box: Box;
  // What was sent last, on its way or refused: leaving the box does not send it again.
  #sent: string | null = null;
  readonly #underway = new Underway<string>();
  // Set while something is typed. It is registered as the user types, so a click right after finds it.
  #stopTyping: (() => void) | null = null;

  constructor(box: Box) {
    this.#box = box;
    // Another value from elsewhere, such as an undo's, takes the place of what was typed. The same one does not, whatever it is
    // read from.
    const value = $derived(box.value());
    $effect(() => {
      void value;
      untrack(() => {
        if (!this.#underway.any) this.drop();
      });
    });
    onDestroy(() => this.#stopTyping?.());
  }

  /** The user typed; what was refused before counts for nothing. */
  type(text: string): void {
    this.#sent = null;
    this.#hold(text);
  }

  readonly drop = (): void => {
    this.#hold(null);
    this.#sent = null;
    this.#box.dropped();
  };

  readonly send = async (): Promise<void> => {
    const typed = this.text;
    if (typed === null || typed === this.#sent) return;
    if (typed === this.#box.value() && !this.#underway.any) {
      this.drop();
      return;
    }
    this.#sent = typed;
    let taken = false;
    try {
      taken = await this.#underway.send(typed, this.#box.send);
    } catch (error) {
      // Nobody knows whether it got there, so it can be sent again.
      if (this.#sent === typed) this.#sent = null;
      throw error;
    }
    if (!taken) return;
    // Another one may have been sent meanwhile.
    if (this.#sent === typed) this.#sent = null;
    // More may have been typed meanwhile.
    if (this.text === typed) this.#hold(null);
  };

  /** The keys of a box: with `lines`, Shift Enter starts a new line in it. */
  key(event: KeyboardEvent, lines = false): void {
    if (event.key === "Enter" && !(lines && event.shiftKey)) {
      event.preventDefault();
      // The Enter that ends an input method's composing sends nothing.
      if (!event.isComposing) void this.send();
    } else if (event.key === "Escape" && this.text !== null) {
      event.preventDefault();
      event.stopPropagation();
      this.drop();
    }
  }

  #hold(text: string | null): void {
    this.text = text;
    if (text === null) {
      this.#stopTyping?.();
      this.#stopTyping = null;
    } else {
      this.#stopTyping ??= typing(this.send);
    }
  }
}
