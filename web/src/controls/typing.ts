/**
 * The boxes that hold something typed and not sent yet. Saving, and opening another map, send it first, without relying on
 * the box losing the focus: a page whose window is not in front gets no blur.
 */
const boxes = new Set<() => void>();

/** A box holds something typed; `send` sends it. Returns the function to call once it no longer does. */
export function typing(send: () => void): () => void {
  boxes.add(send);
  return () => {
    boxes.delete(send);
  };
}

/** Sends everything typed. It goes before whatever is asked of the core after this. */
export function sendTyped(): void {
  for (const send of [...boxes]) send();
}
