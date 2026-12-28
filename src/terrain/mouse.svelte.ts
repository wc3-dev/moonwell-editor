import { sendTyped } from "../controls/index.ts";
import { type MapView, notchesOf } from "../mapView/index.ts";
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
  at = $state.raw<Press | null>(null);
  /** The ground under it; null off the map. */
  ground = $state.raw<Point | null>(null);
  /** The same of what shows: the ground, or the water over it. */
  surface = $state.raw<Point | null>(null);
  /** What it is over, as it was when it or the view last moved with no button down. */
  over = $state.raw<Found | null>(null);
  /** What follows it while the button is down. */
  drag = $state.raw<Drag | null>(null);
  /** Where the last drag left things, until the view has them there. */
  landing = $state.raw<Shows | null>(null);
  readonly #view: MapView;
  readonly #hand: () => Hand;
  #frame = 0;
  /** How much of a notch the wheel has turned since the last whole one. */
  #turned = 0;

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
    const at = { clientX, clientY };
    const ground = pointOf(this.#view.groundUnder(at));
    const surface = pointOf(this.#view.surfaceUnder(at));
    return { ...at, shiftKey, ctrlKey, ground, surface };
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
    this.surface = at.surface;
    if (this.drag) this.drag.move(at);
    else this.#find();
  };

  // At most one of these a frame.
  #next(does: () => void): void {
    cancelAnimationFrame(this.#frame);
    this.#frame = requestAnimationFrame(does);
  }

  /** Has it know what it is over, with the next frame: finding that draws the things once more. */
  #find(): void {
    this.#next(() => {
      if (this.at && !this.drag) this.over = foundAt(this.#view.under(this.at));
    });
  }

  /**
   * The view has moved, so something else lies under the mouse, though that has not moved. The things are looked for once the view
   * has stood still for a frame, as a flight moves it with each.
   */
  readonly viewMoved = (): void => {
    this.#next(() => {
      if (!this.at || this.drag) return;
      this.at = this.#pressOf(this.at);
      this.ground = same(this.ground, this.at.ground);
      this.surface = same(this.surface, this.at.surface);
      this.#find();
    });
  };

  /**
   * The wheel turns, which moves the view but for what the tool in hand does with Ctrl or Shift held. Not with Ctrl on a touchpad,
   * which tells two fingers that spread that way. While the right or the middle button is held, all is the camera's.
   */
  readonly wheel = (event: WheelEvent): void => {
    const { ctrlKey, shiftKey, buttons } = event;
    if (ctrlKey === shiftKey || buttons & 6 || (ctrlKey && this.#view.touchpad)) return;
    // Some browsers turn it sideways with Shift.
    const turned = notchesOf(event) || notchesOf(event, "X");
    if (turned === 0 || !this.#hand().wheel?.(this.#wholeOf(turned), { ctrlKey, shiftKey })) return;
    event.preventDefault();
    event.stopPropagation();
  };

  /** The whole notches that it has turned by now: a touchpad tells of many small ways, and so do some wheels. */
  #wholeOf(turned: number): number {
    // Ten tenths are not quite one.
    this.#turned = Number((this.#turned + turned).toFixed(6));
    const notches = Math.trunc(this.#turned);
    this.#turned -= notches;
    return notches;
  }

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
    this.#find();
    await drag.end(this.#pressOf(event));
    if (this.landing === landing) this.landing = null;
  };

  readonly left = (): void => {
    cancelAnimationFrame(this.#frame);
    this.at = null;
    this.ground = null;
    this.surface = null;
    this.over = null;
  };

  /** What is dragged comes to nothing. Gives whether something was. */
  readonly drop = (): boolean => {
    const { drag } = this;
    this.drag = null;
    if (drag) this.#find();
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

const pointOf = (found: readonly [number, number, number] | null): Point | null =>
  found && [found[0], found[1]];

/** The point there was while the mouse is still at it: the Place tools show nothing where they ended. */
const same = (before: Point | null, now: Point | null): Point | null =>
  before && now && before[0] === now[0] && before[1] === now[1] ? before : now;

/** Whether something shows elsewhere than it is. */
const showsAny = (shows: Shows | null): boolean =>
  !!(shows?.ghosts?.length || shows?.regions?.length || shows?.middle);
