/** How many dialogs are open. While one is, it has the keys and none of the editor's commands runs. */
let open = 0;

/** Whether no key was pressed since a dialog or a menu opened or closed: one that is held may be what did it. */
let spent = false;

/** For a dialog: it opens. Returns the function to call when it closes. */
export function dialogOpens(): () => void {
  open++;
  const closes = menuOpens();
  return () => {
    open--;
    closes();
  };
}

/** For a menu: it opens. Returns the function to call when it closes. */
export function menuOpens(): () => void {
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
