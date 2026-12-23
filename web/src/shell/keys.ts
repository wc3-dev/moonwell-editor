// The presses that are no key of their own: modifiers (AltGr too), a dead key waiting for the next (´ ¨ ^ on a Swedish
// keyboard), an IME's composing, a key the browser can't name, and Caps Lock.
const notKeys = new Set([
  "Control",
  "Shift",
  "Alt",
  "Meta",
  "AltGraph",
  "Dead",
  "Process",
  "Unidentified",
  "CapsLock",
]);

/** What of a key press names its key. */
export type KeyPress = Pick<KeyboardEvent, "key" | "ctrlKey" | "shiftKey" | "altKey">;

/**
 * The key of a press as a command has it: its modifiers and its key, `Ctrl+Shift+N`, `F2`, `Alt+ArrowLeft`. Null for a
 * press that is no key of its own.
 */
export function keyOf(press: KeyPress): string | null {
  if (notKeys.has(press.key)) return null;
  const key =
    press.key === " " ? "Space" : press.key.length === 1 ? press.key.toUpperCase() : press.key;
  return [press.ctrlKey && "Ctrl", press.altKey && "Alt", press.shiftKey && "Shift", key]
    .filter(Boolean)
    .join("+");
}

const arrows: Record<string, string> = {
  ArrowLeft: "←",
  ArrowRight: "→",
  ArrowUp: "↑",
  ArrowDown: "↓",
};

/** A key as the page shows it: `Ctrl Shift N`, `Alt ←`. */
export function shownKey(key: string): string {
  return key
    .split("+")
    .map((part) => arrows[part] ?? part)
    .join(" ");
}

/** Whether what has the focus is a box the user types in. */
export function typingIn(target: EventTarget | null): boolean {
  if (target instanceof HTMLInputElement) {
    return !["checkbox", "radio", "button", "submit", "reset"].includes(target.type);
  }
  return target instanceof HTMLTextAreaElement;
}
