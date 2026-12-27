import { sendTyped } from "../controls/index.ts";
import type { At, MapView } from "../mapView/index.ts";
import { type Found, foundAt } from "./found.ts";
import type { Drag, Hand, Point, Press } from "./hands/hand.ts";

type MouseAt = Pick<PointerEvent, "clientX" | "clientY" | "shiftKey" | "ctrlKey">;
type Shows = Pick<Drag, "ghosts" | "regions" | "middle">;

/**
 * The mouse on the map: where it is, what it is over, and what it drags. The left button is the tool's in hand; another one
 * and the wheel move the view (mapView/steering.ts).
 */
export class Mouse {
  /** Where it is on the page; null while it is not over the map. */
  at = $state.raw<At | null>(null);
  /** The ground under it; null off the map. */
  ground = $state.raw<Point | null>(null);
  /** What it is over, as it was when it last moved with no button down. */
  over = $state.raw<Found | null>(null);
  /** What follows it while the button is down. */
  drag = $state.raw<Drag | null>(null);
  /** Where the last drag left things, until the view has them there. */
  landing = $state.raw<Shows | null>(null);
  readonly #view: MapView;
  readonly #hand: () => Hand;
  #frame = 0;

  /** @param hand What the button does now. */
  constructor(view: MapView, hand: () => Hand) {
    this.#view = view;
    this.#hand = hand;
  }

  /** Where things are dragged to, or were last, until the view has them there or others are; null for nowhere. */
  get shows(): Shows | null {
    return this.landing && !showsAny(this.drag) ? this.landing : this.drag;
  }

  #pressOf({ clientX, clientY, shiftKey, ctrlKey }: MouseAt): Press {
    const [x, y] = this.#view.groundUnder({ clientX, clientY }) ?? [];
    const ground = x === undefined || y === undefined ? null : ([x, y] as const);
    return { clientX, clientY, shiftKey, ctrlKey, ground };
  }

  readonly down = (event: PointerEvent): void => {
    if (event.button !== 0) return;
    // What is typed beside the map is for what is chosen now: the press can choose another before the box loses the focus.
    sendTyped();
    this.drag = this.#hand().press(this.#pressOf(event));
    if (this.drag) this.#view.canvas.setPointerCapture(event.pointerId);
  };

  readonly moved = (event: PointerEvent): void => {
    const at = this.#pressOf(event);
    this.at = at;
    this.ground = at.ground;
    if (this.drag) {
      this.drag.move(at);
      return;
    }
    // At most once a frame: finding what is there draws the things once more.
    cancelAnimationFrame(this.#frame);
    this.#frame = requestAnimationFrame(() => {
      this.over = foundAt(this.#view.under(at));
    });
  };

  /**
   * The wheel turns, which moves the view but for what the tool in hand does with Ctrl or Shift held. Not on a touchpad, which
   * tells two fingers that spread as Ctrl with the wheel. While the right or the middle button is held, all is the camera's.
   */
  readonly wheel = (event: WheelEvent): void => {
    const { ctrlKey, shiftKey, deltaX, deltaY, buttons } = event;
    if (ctrlKey === shiftKey || buttons & 6 || this.#view.touchpad) return;
    // Some browsers turn it sideways with Shift.
    const notches = -Math.sign(deltaY || deltaX);
    if (notches === 0 || !this.#hand().wheel?.(notches, { ctrlKey, shiftKey })) return;
    event.preventDefault();
    event.stopPropagation();
  };

  /**
   * The button is let go. The browser says so once the last button is up, which is another one when two were down, so any
   * button ends a drag.
   */
  readonly up = async (event: PointerEvent): Promise<void> => {
    const { drag } = this;
    if (!drag) return;
    const { ghosts, regions, middle } = drag;
    const landing = { ghosts, regions, middle };
    if (showsAny(landing)) this.landing = landing;
    this.drag = null;
    await drag.end(this.#pressOf(event));
    if (this.landing === landing) this.landing = null;
  };

  readonly left = (): void => {
    cancelAnimationFrame(this.#frame);
    this.at = null;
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

  /** Lets go of all that is of the map that was open. */
  forget(): void {
    this.drop();
    this.over = null;
    this.landing = null;
  }
}

/** Whether something shows elsewhere than it is. */
const showsAny = (shows: Shows | null): boolean =>
  !!(shows?.ghosts?.length || shows?.regions?.length || shows?.middle);
