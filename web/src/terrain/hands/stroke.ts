import type { MapPoint } from "../../bridge/index.ts";
import type { Drag, Point, Press } from "./hand.ts";
import { Queue } from "./queue.ts";

/** Sends some points of a stroke; gives nothing when the core refused them. */
type Send = (points: MapPoint[]) => Promise<unknown>;

type Pace = {
  /** How far apart its points are, in the map's units. */
  apart: number;
  /** Whether it goes on while the mouse is still. */
  repeats: boolean;
};

/** How often a stroke that repeats has another point, in milliseconds. */
const every = 100;

/**
 * A brush going over the ground, from the button's press to its release. It sends its points as they come.
 */
export class Stroke implements Drag {
  readonly #points: Queue<MapPoint>;
  readonly #apart: number;
  readonly #timer: ReturnType<typeof setInterval> | undefined;
  #last: Point;
  /** Whether the mouse has been off the map since the last point. */
  #left = false;

  constructor(from: Point, { apart, repeats }: Pace, send: Send) {
    this.#points = new Queue(send, () => this.end());
    this.#apart = apart;
    this.#last = from;
    this.#add(from);
    if (repeats) this.#timer = setInterval(() => this.#add(this.#last), every);
  }

  move({ ground }: Press): void {
    if (!ground) {
      this.#left = true;
      return;
    }
    const [x, y] = this.#last;
    const [right, ahead] = [ground[0] - x, ground[1] - y];
    const steps = Math.floor(Math.hypot(right, ahead) / this.#apart);
    // The browser tells of a quick mouse at places far apart, and the stroke goes over the ground between them. It does not cross
    // the map from where the mouse left it to where it comes back.
    for (let step = this.#left ? Math.max(steps, 1) : 1; step <= steps; step++) {
      this.#add([x + (right * step) / steps, y + (ahead * step) / steps]);
    }
    this.#left = false;
  }

  readonly end = (): void => clearInterval(this.#timer);
  readonly drop = this.end;

  #add(at: Point): void {
    this.#last = at;
    this.#points.add({ x: at[0], y: at[1] });
  }
}
