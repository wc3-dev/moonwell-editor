import { onDestroy } from "svelte";
import type { FieldPanel } from "./panel.svelte.ts";

/**
 * Tells in the status bar why a value was refused once its row is gone, and with it the box with what was typed: the user went
 * on to another object, or closed the category. Made while the row starts. It is told what is wrong with the row's last value,
 * "" for nothing, and gives that back.
 */
export function refusals(panel: () => FieldPanel): (problem: string) => string {
  let object = "";
  let problem = "";
  let gone = false;
  const tell = () => {
    if (problem) panel().sayRefused(object, problem);
  };
  // Another object has rows of its own, so it stays the one whose row this is.
  $effect(() => {
    object = panel().object?.name ?? "";
  });
  onDestroy(() => {
    gone = true;
    tell();
  });
  return (now) => {
    problem = now;
    // The answer can come after the row has gone.
    if (gone) tell();
    return now;
  };
}
