import type { MapPick } from "../controls/index.ts";
import type { MapView } from "../mapView/index.ts";
import { type Found, foundAt } from "./found.ts";
import type { Drag, Hand, Point, Press } from "./hands/hand.ts";

type MouseAt = Pick<PointerEvent, "clientX" | "clientY" | "shiftKey" | "ctrlKey">;

/**
 * The mouse on the map: where it is, what it is over, and what it drags. The left button is the tool's in hand; the middle one
 * and the wheel move the view (mapView/steering.ts).
 */
export class Mouse {
  /** The ground under it; null off the map. */
  ground = $state.raw<Point | null>(null);
  /** What it is over, as it was when it last moved with no button down. */
  over = $state.raw<Found | null>(null);
  /** What follows it while the button is down. */
  drag = $state.raw<Drag | null>(null);
  readonly #view: MapView;
  readonly #hand: () => Hand;
  readonly #wanted: () => MapPick | null;
  #frame = 0;

  /**
   * @param hand What the button does now.
   * @param wanted The only thing it can be over; null for anything.
   */
  constructor(view: MapView, hand: () => Hand, wanted: () => MapPick | null) {
    this.#view = view;
    this.#hand = hand;
    this.#wanted = wanted;
  }

  #pressOf({ clientX, clientY, shiftKey, ctrlKey }: MouseAt): Press {
    const [x, y] = this.#view.groundUnder({ clientX, clientY }) ?? [];
    const ground = x === undefined || y === undefined ? null : ([x, y] as const);
    return { clientX, clientY, shiftKey, ctrlKey, ground };
  }

  readonly down = (event: PointerEvent): void => {
    if (event.button !== 0) return;
    this.drag = this.#hand().press(this.#pressOf(event));
    if (this.drag) this.#view.canvas.setPointerCapture(event.pointerId);
  };

  readonly moved = (event: PointerEvent): void => {
    const at = this.#pressOf(event);
    this.ground = at.ground;
    if (this.drag) {
      this.drag.move(at);
      return;
    }
    // At most once a frame: finding what is there draws the things once more.
    cancelAnimationFrame(this.#frame);
    this.#frame = requestAnimationFrame(() => {
      this.over = foundAt(this.#view.under(at), this.#wanted());
    });
  };

  /**
   * The button is let go. The browser says so once the last button is up, which is another one when two were down, so any
   * button ends a drag.
   */
  readonly up = (event: PointerEvent): void => {
    const { drag } = this;
    this.drag = null;
    drag?.end(this.#pressOf(event));
  };

  readonly left = (): void => {
    cancelAnimationFrame(this.#frame);
    this.ground = null;
    this.over = null;
  };

  /** What is dragged comes to nothing. Gives whether something was. */
  readonly drop = (): boolean => {
    const { drag } = this;
    this.drag = null;
    drag?.drop?.();
    return drag !== null;
  };
}
