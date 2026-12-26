import type { PlacedThing } from "../../bridge/index.ts";
import type { MapView } from "../../mapView/index.ts";
import { type Change, fits, ghostsOf, make, middleAfter, middleOf } from "../change.ts";
import {
  type GizmoPart,
  type GizmoShape,
  gripOf,
  holdRing,
  isRing,
  moveOf,
  type Pivot,
  partAt,
  shapeOf,
  type Turning,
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

  /** Its middle, that of the things, with which it goes while they are moved; null while it is not there. */
  readonly #pivot: Pivot | null = $derived.by(() => {
    const { chosen, mouse, pictures, view } = this.#kit;
    if (!this.#chooses() || chosen.things.length === 0) return null;
    // Where the middle of a model is, is known once it has loaded.
    void pictures;
    const { drag, shows } = mouse;
    // A ring stays under the mouse, whatever turns in it.
    if (drag instanceof Pull && isRing(drag.part)) return drag.pivot;
    const ghosts = (shows?.middle && shows.ghosts) || [];
    const things = ghosts.length > 0 ? ghosts : chosen.things;
    const [first] = things;
    if (first && chosen.things.length === 1) return view.middleOf(first);
    return [...(shows?.middle ?? middleOf(chosen.things)), heightOf(view, things)];
  });

  /** Whether it is on what is chosen. */
  readonly isThere: boolean = $derived(this.#pivot !== null);

  /** Where its parts are on the view; null while it is not there. */
  readonly shape: GizmoShape | null = $derived.by(() => {
    const { chosen, drawn, mouse, seen, view } = this.#kit;
    const { clientWidth, clientHeight } = view.canvas;
    // What is seen is another each time the camera moves, or the view gets another size.
    if (!this.#pivot || seen.length === 0 || clientWidth * clientHeight === 0) return null;
    const { drag } = mouse;
    // Only doodads and destructables can tilt, and only in a map whose file has room for it.
    const tilts = drawn.scene?.tilts === true && chosen.doodads.length > 0;
    return shapeOf(view, this.#pivot, tilts, drag instanceof Pull ? drag.turning : null);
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
    if (!part || !pivot) return null;
    if (isRing(part)) {
      const held = holdRing(view, part, pivot, at, (point) => onView(view, point));
      const follow = (to: Press): Change | null => {
        const turn = held?.turnTo(to, to.ctrlKey) ?? null;
        return turn === null ? null : { by: [0, 0], turn, about: part };
      };
      return held && new Pull(this.#kit, part, pivot, follow, held.from);
    }
    const from = gripOf(part, view.ray(at), pivot);
    const follow = (to: Press): Change | null => {
      const grip = gripOf(part, view.ray(to), pivot);
      return from && grip && moveOf(from, grip, to.ctrlKey);
    };
    return from && new Pull(this.#kit, part, pivot, follow);
  }
}

/** The height halfway between the lowest and the highest of the middles of some things. */
function heightOf(view: Pick<MapView, "middleOf">, things: readonly PlacedThing[]): number {
  const heights = things.map((thing) => view.middleOf(thing)[2]);
  const least = heights.reduce((a, b) => Math.min(a, b), Infinity);
  return (least + heights.reduce((a, b) => Math.max(a, b), -Infinity)) / 2;
}

/**
 * A part of the gizmo follows the mouse, and the things chosen with it. Where there is no room for them they stay as they last
 * had some, unless Shift is held.
 */
class Pull implements Drag {
  readonly part: GizmoPart;
  /** Where the gizmo's middle was when it was taken hold of. */
  readonly pivot: Pivot;
  #change = $state.raw<Change>({ by: [0, 0], turn: 0 });
  readonly #kit: Kit;
  readonly #follow: (to: Press) => Change | null;
  readonly #from: number;

  /**
   * @param follow What has become of the things with the mouse somewhere; null for no other than before.
   * @param from The angle at which a ring is held, in radians.
   */
  constructor(
    kit: Kit,
    part: GizmoPart,
    pivot: Pivot,
    follow: (to: Press) => Change | null,
    from = 0,
  ) {
    this.#kit = kit;
    this.part = part;
    this.pivot = pivot;
    this.#follow = follow;
    this.#from = from;
  }

  move(to: Press): void {
    const follows = this.#follow(to);
    const change = follows && { ...follows, overlap: to.shiftKey };
    if (change && fits(this.#kit, change)) this.#change = change;
  }

  /** The ring that is held, and how far it has turned; null while it is an arrow or the square. */
  get turning(): Turning | null {
    if (!isRing(this.part)) return null;
    return { ring: this.part, from: this.#from, to: this.#from + this.#change.turn };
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
