/**
 * The boxes that hold something typed and not sent yet. Saving, opening another map and going to another page send it first,
 * without relying on the box losing the focus: a page whose window is not in front gets no blur, and the arrows beside a
 * number leave the focus where it was.
 */
const boxes = new Set<() => void>();

/** A box holds something typed; `send` sends it. Returns the function to call once it no longer does. */
export function typing(send: () => void): () => void {
  boxes.add(send);
  return () => {
    boxes.delete(send);
  };
}

/**
 * What is typed in a box of any make, such as an editor of code. The box says `changed` when the user types in it, and `send`
 * when it loses the focus or goes. A save asks for it too. What was typed is sent once. While `holds` says there is some, the
 * box takes no other text.
 */
export function typedText(read: () => string, send: (text: string) => void) {
  let stop: (() => void) | null = null;
  const sendNow = () => {
    if (!stop) return;
    stop();
    stop = null;
    send(read());
  };
  return {
    changed: () => {
      stop ??= typing(sendNow);
    },
    send: sendNow,
    holds: () => stop !== null,
  };
}

/** Whether a box holds something typed that is not sent yet. */
export const isTyping = (): boolean => boxes.size > 0;

/** Sends everything typed. It goes before whatever is asked of the core after this. */
export function sendTyped(): void {
  for (const send of [...boxes]) send();
}
