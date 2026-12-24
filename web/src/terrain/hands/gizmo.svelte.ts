import type { PlacedThing } from "../../bridge/index.ts";
import { type Change, ghostsOf, make, middleAfter, middleOf } from "../change.ts";
import {
  changeOf,
  type GizmoPart,
  type GizmoShape,
  gripOf,
  type Pivot,
  partAt,
  shapeOf,
} from "../gizmo.ts";
import type { Kit } from "../kit.ts";
import { type Drag, onView, type Point, type Press } from "./hand.ts";

/**
 * The gizmo that moves and turns the things chosen (gizmo.ts). It is there while a press of the button chooses things, and has
 * the mouse before what is under it.
 */
export class Gizmo {
  readonly #kit: Kit;
  readonly #chooses: () => boolean;

  /** @param chooses Whether a press chooses things now. */
  constructor(kit: Kit, chooses: () => boolean) {
    this.#kit = kit;
    this.#chooses = chooses;
  }

  /** Its middle, which goes with the things while they are dragged; null while it is not there. */
  readonly #pivot: Pivot | null = $derived.by(() => {
    const { chosen, mouse, view } = this.#kit;
    if (!this.#chooses() || chosen.things.length === 0) return null;
    const [x, y] = mouse.shows?.middle ?? middleOf(chosen.things);
    return [x, y, view.surfaceAt(x, y)];
  });

  /** Where its parts are on the view; null while it is not there. */
  readonly shape: GizmoShape | null = $derived.by(() => {
    const { mouse, seen, view } = this.#kit;
    const { clientWidth, clientHeight } = view.canvas;
    // What is seen is another each time the camera moves, or the view gets another size.
    if (!this.#pivot || seen.length === 0 || clientWidth * clientHeight === 0) return null;
    const { drag } = mouse;
    return shapeOf(view, this.#pivot, drag instanceof Pull ? drag.turning : null);
  });

  /** The part that is dragged; null for none. */
  get held(): GizmoPart | null {
    const { drag } = this.#kit.mouse;
    return drag instanceof Pull ? drag.part : null;
  }

  /** The part under the mouse; null for none, and while something is dragged. */
  readonly over: GizmoPart | null = $derived.by(() => {
    const { mouse, view } = this.#kit;
    return this.shape && mouse.at && !mouse.drag
      ? partAt(this.shape, onView(view, mouse.at))
      : null;
  });

  /** The button goes down: what follows the mouse if it is on a part, else nothing. */
  press(at: Press): Drag | null {
    const { view } = this.#kit;
    const pivot = this.#pivot;
    const part = this.shape && partAt(this.shape, onView(view, at));
    const from = part && pivot && gripOf(part, view.ray(at), pivot);
    return from && pivot ? new Pull(this.#kit, part, pivot, from) : null;
  }
}

/** A part of the gizmo follows the mouse, and the things chosen with it. */
class Pull implements Drag {
  readonly part: GizmoPart;
  #change = $state.raw<Change>({ by: [0, 0], turn: 0 });
  readonly #kit: Kit;
  readonly #pivot: Pivot;
  readonly #from: Point;

  constructor(kit: Kit, part: GizmoPart, pivot: Pivot, from: Point) {
    this.#kit = kit;
    this.part = part;
    this.#pivot = pivot;
    this.#from = from;
  }

  move(to: Press): void {
    const grip = gripOf(this.part, this.#kit.view.ray(to), this.#pivot);
    if (grip) this.#change = changeOf(this.part, this.#from, grip, to.ctrlKey);
  }

  /** The angles at which it began to turn and is now; null while it moves. */
  get turning(): [from: number, to: number] | null {
    if (this.part !== "turn") return null;
    const from = Math.atan2(this.#from[1], this.#from[0]);
    return [from, from + this.#change.turn];
  }

  get ghosts(): PlacedThing[] {
    return ghostsOf(this.#kit, this.#change);
  }

  get middle(): Point {
    return middleAfter(this.#kit, this.#change);
  }

  end(): Promise<void> {
    return make(this.#kit, this.#change);
  }
}
