import { on } from "svelte/events";
import { typing } from "./typing.ts";

/**
 * The box of a new name, as an attachment: it has the cursor with the name selected, and is left once. `leave` gets what was
 * typed after Enter, a click elsewhere or a save, and null after Esc or when the name is as it was. After a key or a save,
 * `next` has the focus.
 */
export function renameBox(
  leave: (name: string | null) => unknown,
  next?: () => { focus(options?: FocusOptions): void } | undefined,
) {
  return (box: HTMLInputElement) => {
    box.focus({ preventScroll: true });
    box.select();
    const before = box.value;
    let left = false;
    // Set while something is typed.
    let stopTyping: (() => void) | undefined;
    const leaveOnce = (name: string | null) => {
      if (left) return;
      left = true;
      stopTyping?.();
      leave(name === before ? null : name);
    };
    const goOn = () => next?.()?.focus({ preventScroll: true });
    const send = () => {
      const focused = document.activeElement === box;
      leaveOnce(box.value);
      if (focused) goOn();
    };
    const input = () => {
      if (!left) stopTyping ??= typing(send);
    };
    const key = (event: KeyboardEvent) => {
      // Those with Ctrl or Alt and F1 to F12 are the window's, as from any box. The rest are no commands while a name is typed.
      const plain = !event.ctrlKey && !event.altKey && !/^F\d+$/.test(event.key);
      if (plain) event.stopPropagation();
      if (event.isComposing || !["Enter", "Escape"].includes(event.key)) return;
      event.preventDefault();
      leaveOnce(event.key === "Enter" ? box.value : null);
      goOn();
    };
    // A box that goes, with its page or a row scrolled out of view, loses the focus while Svelte draws. Only a listener of
    // Svelte's own may change what is shown then.
    const stops = [
      on(box, "input", input),
      on(box, "keydown", key),
      on(box, "blur", () => leaveOnce(box.value)),
    ];
    return () => {
      stopTyping?.();
      for (const stop of stops) stop();
    };
  };
}
