/**
 * The box of a new name, as an attachment: it has the cursor with the name selected, and is left once. `leave` gets what was
 * typed after Enter or a click elsewhere, and null after Esc. After a key, `next` has the focus.
 */
export function renameBox(
  leave: (name: string | null) => unknown,
  next?: () => HTMLElement | undefined,
) {
  return (box: HTMLInputElement) => {
    box.focus({ preventScroll: true });
    box.select();
    let left = false;
    const leaveOnce = (name: string | null) => {
      if (left) return;
      left = true;
      leave(name);
    };
    const key = (event: KeyboardEvent) => {
      event.stopPropagation();
      if (event.isComposing || !["Enter", "Escape"].includes(event.key)) return;
      event.preventDefault();
      leaveOnce(event.key === "Enter" ? box.value : null);
      next?.()?.focus({ preventScroll: true });
    };
    const blur = () => leaveOnce(box.value);
    box.addEventListener("keydown", key);
    box.addEventListener("blur", blur);
    return () => {
      box.removeEventListener("keydown", key);
      box.removeEventListener("blur", blur);
    };
  };
}
