/** How many dialogs are open. While one is, it has the keys and none of the editor's commands runs. */
let open = 0;

/** The menus that are open, and the other panels that would lie over a dialog, by how each closes. */
const menus = new Set<() => void>();
const panels = new Set<() => void>();

/** Whether no key was pressed since a dialog or a menu opened or closed: one that is held may be what did it. */
let spent = false;

/** For a dialog: it opens, and what would lie over it closes. Returns the function to call when it closes. */
export function dialogOpens(): () => void {
  open++;
  closeMenus();
  for (const close of [...panels]) close();
  const closes = pressOpens();
  return () => {
    open--;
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
  return open > 0;
}

/**
 * A key that is held is one press. The one that opened or closed a dialog or a menu would go on in what has the focus then, such
 * as the button that opens it. In a dialog every Enter is one press, but in a text, where each is a line.
 */
function onHeld(event: KeyboardEvent): void {
  if (!event.repeat) {
    spent = false;
    if (open === 0) window.removeEventListener("keydown", onHeld, true);
  } else if (spent || (event.key === "Enter" && !hasLines(event.target))) {
    event.preventDefault();
    event.stopPropagation();
  }
}

function hasLines(target: EventTarget | null): boolean {
  return target instanceof Element && target.closest("textarea, [contenteditable]") !== null;
}
