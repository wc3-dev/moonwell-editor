import type { MapPoint } from "../../bridge/index.ts";
import type { Drag, Point, Press } from "./hand.ts";
import { Queue } from "./queue.ts";

/** Sends some points of a stroke, and whether nothing comes after them; gives nothing when the core refused them. */
type Send = (points: MapPoint[], last: boolean) => Promise<unknown>;

/** What comes after a stroke's last point. */
const over = "over";

/** How far apart its points are, in the map's units: near enough that it passes no corner of the ground by. */
const apart = 32;

/**
 * A brush going over the ground, from the button's press to its release, or to where the mouse leaves the map. It sends its points
 * as they come. Held still it does no more, as World Editor's.
 */
export class Stroke implements Drag {
  readonly #points: Queue<MapPoint | typeof over>;
  readonly #edge: (from: Point, to: Press) => Point | null;
  /** The last point, and where the mouse was last on the map, which can be some way on. */
  #last: Point;
  #at: Point;
  /** Whether the mouse is off the map. */
  #left = false;

  /** @param edge Where the mouse went over the map's edge, from its last place to one that is off the map; null when that is not known. */
  constructor(
    from: Point,
    send: Send,
    edge: (from: Point, to: Press) => Point | null = () => null,
  ) {
    this.#points = new Queue((parts) => {
      const points = parts.filter((each) => each !== over);
      return send(points, points.length < parts.length);
    });
    this.#edge = edge;
    this.#last = from;
    this.#at = from;
    this.#add(from);
  }

  move(to: Press): void {
    const { surface } = to;
    if (surface) {
      // It does not cross the map from where the mouse left it to where it comes back.
      if (this.#left) this.#add(surface);
      else this.#go(surface);
    } else if (!this.#left) {
      const edge = this.#edge(this.#at, to);
      if (edge) this.#go(edge);
      this.#rest();
    }
    this.#left = !surface;
  }

  /** Ends it, which is done once the core has answered all of it. */
  readonly end = (): Promise<void> => {
    this.#rest();
    this.#points.add(over);
    return this.#points.done();
  };

  // What is left of the way since the last point is painted too: the outline is around it.
  #rest(): void {
    const [x, y] = this.#at;
    if (x !== this.#last[0] || y !== this.#last[1]) this.#add(this.#at);
  }

  // The browser tells of a quick mouse at places far apart, and the stroke goes over the ground between them.
  #go(to: Point): void {
    const [x, y] = this.#last;
    const [right, ahead] = [to[0] - x, to[1] - y];
    const steps = Math.floor(Math.hypot(right, ahead) / apart);
    for (let step = 1; step < steps; step++) {
      this.#add([x + (right * step) / steps, y + (ahead * step) / steps]);
    }
    if (steps > 0) this.#add(to);
    this.#at = to;
  }

  #add(at: Point): void {
    this.#last = at;
    this.#at = at;
    this.#points.add({ x: at[0], y: at[1] });
  }
}
