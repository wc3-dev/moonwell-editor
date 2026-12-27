/**
 * Has a key with Alt or Ctrl go past Bits UI's radio group to what is around it. That takes an arrow for its own whatever is held, so
 * the window would never go back with Alt and Left.
 */
export function passOn(event: KeyboardEvent & { currentTarget: HTMLElement }): void {
  if (!event.altKey && !event.ctrlKey) return;
  event.stopPropagation();
  const passed = new KeyboardEvent(event.type, event);
  if (event.currentTarget.parentElement?.dispatchEvent(passed) === false) event.preventDefault();
}
