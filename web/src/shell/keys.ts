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
export type KeyPress = Pick<KeyboardEvent, "key" | "ctrlKey" | "shiftKey" | "altKey"> & {
  /** Where the key is on the keyboard. */
  code?: string;
};

const withModifiers = ({ ctrlKey, altKey, shiftKey }: KeyPress, key: string): string =>
  [ctrlKey && "Ctrl", altKey && "Alt", shiftKey && "Shift", key].filter(Boolean).join("+");

/** A digit of the number pad: it is another key than the same one over the letters. */
const padDigit = /^Numpad\d$/;

/**
 * The key of a press as a command has it: its modifiers and its key, `Ctrl+Shift+N`, `F2`, `Alt+ArrowLeft`, `Numpad0`. Null for a
 * press that is no key of its own.
 */
export function keyOf(press: KeyPress): string | null {
  if (notKeys.has(press.key)) return null;
  const { code = "", key } = press;
  if (/^\d$/.test(key) && padDigit.test(code)) return withModifiers(press, code);
  if (key === " ") return withModifiers(press, "Space");
  return withModifiers(press, key.length === 1 ? key.toUpperCase() : key);
}

/** Whether a key writes in letters that no command has, such as ы. */
const isForeign = (key: string): boolean => /^\p{L}+$/u.test(key) && !/\p{Script=Latin}/u.test(key);

/** The signs of a Latin keyboard in whose places another can have letters, such as б for the comma. */
const signs: Record<string, string> = { Comma: ",", Period: ".", Backquote: "`" };

/**
 * The keys that a press can stand for, the likeliest first, and the one that goes by the place on the keyboard last. The digits and
 * the brackets are keys also where a keyboard has other characters in their places, as a Swedish one has Å and ¨ for the brackets
 * and a French one & for 1. So are the letters, and some signs, where it has none of the Latin ones, as a Russian one has ы for S.
 */
export function keysOfPress(press: KeyPress): string[] {
  const { code = "", key } = press;
  const letter = isForeign(key) ? (/^Key([A-Z])$/.exec(code)?.[1] ?? signs[code]) : undefined;
  const place =
    code === "BracketLeft"
      ? "["
      : code === "BracketRight"
        ? "]"
        : (/^Digit(\d)$/.exec(code)?.[1] ?? letter);
  const keys = [keyOf(press), place === undefined ? null : withModifiers(press, place)];
  return [...new Set(keys.filter((key) => key !== null))];
}

const arrows: Record<string, string> = {
  ArrowLeft: "←",
  ArrowRight: "→",
  ArrowUp: "↑",
  ArrowDown: "↓",
};

/** A key as the page shows it: `Ctrl Shift N`, `Alt ←`. */
export function shownKey(key: string): string {
  // Not at the last character, which can be the + key itself: `Ctrl++`.
  return key
    .split(/\+(?=.)/)
    .map((part) => arrows[part] ?? part.replace(/^Numpad(?=\d$)/, "Num "))
    .join(" ");
}

/** Whether something is a box for text of the browser's own. */
export function isTextBox(target: EventTarget | null): boolean {
  if (target instanceof HTMLInputElement) {
    return !["checkbox", "radio", "range", "button", "submit", "reset"].includes(target.type);
  }
  if (target instanceof HTMLTextAreaElement) return true;
  return target instanceof HTMLElement && target.isContentEditable === true;
}

/**
 * The commands whose keys are the window's, where what has the focus takes every key it gets, such as an editor of code or a
 * terminal. It says so with `data-leaves-keys` around it: the commands by their ids, with `pages` for those that show a page, or nothing
 * for those a text box leaves too. Null for anything else.
 */
export function leftKeys(target: EventTarget | null): string | null {
  const taking = target instanceof Element ? target.closest("[data-leaves-keys]") : null;
  return taking?.getAttribute("data-leaves-keys") ?? null;
}

/** Whether what has the focus is a box the user types in. */
export function typingIn(target: EventTarget | null): boolean {
  return isTextBox(target) || leftKeys(target) !== null;
}

/**
 * Whether text is selected on the page that a copy would take. A box the user has left keeps its selection, which the browser
 * still gives as the page's: that one does not count. Nor does one that the user has pressed the mouse beside since, on what
 * cannot be selected itself, such as a thing on the map: the browser keeps that too.
 */
export function hasTextToCopy(
  selection: Selection | null,
  pressed: EventTarget | null = null,
): boolean {
  if (!selection || selection.toString() === "") return false;
  const { anchorNode, anchorOffset } = selection;
  const at = anchorNode?.childNodes[anchorOffset];
  const inBox = at instanceof HTMLInputElement || at instanceof HTMLTextAreaElement;
  if (inBox) return at === document.activeElement;
  return !(pressed instanceof Node) || selection.getRangeAt(0).intersectsNode(pressed);
}

const isIn = (target: EventTarget | null, selector: string): boolean =>
  target instanceof Element && target.closest(selector) !== null;

/**
 * Whether what has the focus is in a menu, a list of choices or another small panel over the page. The button of a dropdown keeps
 * the focus while its list is open.
 */
export const inPopup = (target: EventTarget | null) =>
  isIn(target, "[data-popup], button[role='combobox'][aria-expanded='true']");

/**
 * Whether a key is for what has the focus, whatever command it stands for: Enter and Space for a button, Space for a check
 * box, the keys that move a slider, those that go to the ends of a list or a page on in it, and in a box or a popup every key that
 * is pressed without Ctrl or Alt, but for F1 to F12.
 */
export function isOwn(target: EventTarget | null, key: string): boolean {
  if (["Enter", "Space"].includes(key) && isIn(target, "button, a, [role='option']")) return true;
  if (key === "Space" && isIn(target, "input[type='checkbox']")) return true;
  if (/^(Arrow|Page|Home|End)/.test(key) && isIn(target, "input[type='range']")) return true;
  if (/^(Shift\+)?(Page|Home|End)/.test(key) && isIn(target, "[role='tree'], [role='listbox']")) {
    return true;
  }
  const plain = !/^(Ctrl|Alt)\+|^(Shift\+)?F\d+$/.test(key);
  return plain && (typingIn(target) || inPopup(target));
}
