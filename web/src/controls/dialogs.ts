/** How many dialogs are open. While one is, it has the keys and none of the editor's commands runs. */
let open = 0;

/** For a dialog: it opens. Returns the function to call when it closes. */
export function dialogOpens(): () => void {
  open++;
  return () => {
    open--;
  };
}

/** Whether a dialog is open. */
export function dialogOpen(): boolean {
  return open > 0;
}
