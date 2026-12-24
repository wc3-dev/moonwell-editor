/** How far a press can move and still be a click, in pixels. */
const reach = 4;

/**
 * The right button where a drag with it moves the view: a press opens a menu where it is let go, unless it moved, as in
 * Blueprints. Both are for the events on their way down (capture).
 */
export class RightPress {
  #from: { x: number; y: number } | null = null;

  readonly onpointerdown = ({ button, clientX, clientY }: PointerEvent): void => {
    if (button === 2) this.#from = { x: clientX, y: clientY };
  };

  readonly oncontextmenu = (event: MouseEvent): void => {
    const from = this.#from;
    this.#from = null;
    if (!from || Math.hypot(event.clientX - from.x, event.clientY - from.y) <= reach) return;
    event.preventDefault();
    event.stopPropagation();
  };
}
