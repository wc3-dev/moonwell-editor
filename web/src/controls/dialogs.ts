import { getContext, hasContext, setContext } from "svelte";

const held = Symbol("held");

/**
 * For what shows the pages: their dialogs take no key and no click while `areHeld` says so. On the page they are not inside of what
 * opens them, so its own `inert` does not count for them.
 */
export const holdDialogs = (areHeld: () => boolean): void => void setContext(held, areHeld);

/** For a dialog: says whether it is held so. */
export const dialogHeld = (): (() => boolean) =>
  hasContext(held) ? getContext(held) : () => false;

/** What is said of a dialog: whether the editor's commands run while it is on top. */
type Opened = { commands: boolean };

/** The dialogs that are open, the last on top. */
const open: Opened[] = [];

/** The menus that are open, and the other panels that would lie over a dialog, by how each closes. */
const menus = new Set<() => void>();
const panels = new Set<() => void>();

/** Whether no key was pressed since a dialog or a menu opened or closed: one that is held may be what did it. */
let spent = false;

/**
 * For a dialog: it opens, and what would lie over it closes. Returns the function to call when it closes.
 * @param commands Whether the editor's commands run while it is on top; else it has all keys.
 */
export function dialogOpens(commands = false): () => void {
  const opened = { commands };
  open.push(opened);
  closeMenus();
  for (const close of [...panels]) close();
  const closes = pressOpens();
  return () => {
    open.splice(open.indexOf(opened), 1);
    closes();
  };
}

/** For a menu, with how it closes: it opens. Returns the function to call when it closes. */
export function menuOpens(close: () => void): () => void {
  menus.add(close);
  const closes = pressOpens();
  return () => {
    menus.delete(close);
    closes();
  };
}

/** For a panel that would lie over a dialog, with how it closes: it opens. Returns the function to call when it closes. */
export function panelOpens(close: () => void): () => void {
  panels.add(close);
  return () => {
    panels.delete(close);
  };
}

/** Closes the menus that are open, as something else comes. */
export function closeMenus(): void {
  for (const close of [...menus]) close();
}

/** For what the press of a key can open: it opens. Returns the function to call when it closes. */
export function pressOpens(): () => void {
  const spend = () => {
    spent = true;
    window.addEventListener("keydown", onHeld, true);
  };
  spend();
  return spend;
}

/** Whether a dialog is open. */
export function dialogOpen(): boolean {
  return open.length > 0;
}

/** Whether the dialog on top has all keys, and none of the editor's commands runs. */
export function dialogHasKeys(): boolean {
  return open.at(-1)?.commands === false;
}

/**
 * A key that is held is one press. The one that opened or closed a dialog or a menu would go on in what has the focus then, such
 * as the button that opens it. In a dialog every Enter is one press, but in a text, where each is a line.
 */
function onHeld(event: KeyboardEvent): void {
  if (!event.repeat) {
    spent = false;
    if (open.length === 0) window.removeEventListener("keydown", onHeld, true);
  } else if (spent || (event.key === "Enter" && !hasLines(event.target))) {
    event.preventDefault();
    event.stopPropagation();
  }
}

function hasLines(target: EventTarget | null): boolean {
  return target instanceof Element && target.closest("textarea, [contenteditable]") !== null;
}
