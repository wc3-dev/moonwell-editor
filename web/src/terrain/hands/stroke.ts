import type { MapPoint } from "../../bridge/index.ts";
import { typing } from "../../controls/index.ts";
import type { Drag, Point, Press } from "./hand.ts";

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
 * A brush going over the ground, from the button's press to its release. It sends one step at a time: the points gathered
 * meanwhile go together in the next.
 */
export class Stroke implements Drag {
  readonly #send: Send;
  readonly #apart: number;
  readonly #timer: ReturnType<typeof setInterval> | undefined;
  #gathered: MapPoint[] = [];
  #last: Point;
  /** Whether the mouse has been off the map since the last point. */
  #left = false;
  #sending = false;

  constructor(from: Point, { apart, repeats }: Pace, send: Send) {
    this.#send = send;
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
    this.#gathered.push({ x: at[0], y: at[1] });
    if (!this.#sending) void this.#go();
  }

  async #go(): Promise<void> {
    this.#sending = true;
    // A save that is asked for meanwhile comes after what is gathered.
    const settled = typing(() => void this.#step());
    while (this.#gathered.length > 0) {
      if ((await this.#step()) !== undefined) continue;
      this.end();
      this.#gathered = [];
    }
    settled();
    this.#sending = false;
  }

  #step(): Promise<unknown> {
    const points = this.#gathered;
    this.#gathered = [];
    return points.length > 0 ? this.#send(points) : Promise.resolve(null);
  }
}
