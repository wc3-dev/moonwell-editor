import { tick } from "svelte";

/**
 * For a box whose text was taken: selects that, so that what is typed from here on takes its place, and is for the box that opens next.
 * Gives what puts the cursor back where it was, for when none does.
 */
export function giveWay(box: HTMLInputElement | HTMLTextAreaElement): () => Promise<void> {
  const { selectionStart, selectionEnd } = box;
  box.select();
  return async () => {
    await tick();
    box.setSelectionRange(selectionStart, selectionEnd);
  };
}
