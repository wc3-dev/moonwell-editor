import type { PlacedThing } from "../../bridge/index.ts";
import { type Change, ghostsOf, make, middleAfter } from "../change.ts";
import { type Box, boxOf, thingsInBox, toggled } from "../choosing.ts";
import type { Kit } from "../kit.ts";
import { type Drag, type Hand, isDragged, onView, type Point, type Press } from "./hand.ts";

/**
 * The Select tools for placed things: a click chooses one, and with Shift or Ctrl adds it or takes it out. A drag from the
 * ground chooses those in a box, and a drag of one that is chosen moves all that are, as their gizmo does.
 */
export class ThingsHand implements Hand {
  readonly #kit: Kit;

  constructor(kit: Kit) {
    this.#kit = kit;
  }

  press(at: Press): Drag | null {
    const { gizmo, view } = this.#kit;
    const pull = gizmo.press(at);
    if (pull) return pull;
    const thing = view.under(at)?.thing;
    return thing ? this.pressThing(thing, at) : new Boxing(this.#kit, at);
  }

  pressThing(thing: PlacedThing, at: Press): Drag | null {
    const { chosen } = this.#kit;
    if (at.shiftKey || at.ctrlKey) {
      chosen.choose(toggled(chosen.numbers, [thing.number]));
      return null;
    }
    if (!chosen.numbers.includes(thing.number)) chosen.choose([thing.number]);
    return new Carrying(this.#kit, thing, at);
  }
}

/** The things chosen follow the mouse, once it has gone some way. */
class Carrying implements Drag {
  /** How far they are carried; null before that. */
  #change = $state.raw<Change | null>(null);
  readonly #kit: Kit;
  readonly #thing: PlacedThing;
  readonly #start: Press;
  readonly #from: Point;

  constructor(kit: Kit, thing: PlacedThing, start: Press) {
    this.#kit = kit;
    this.#thing = thing;
    this.#start = start;
    this.#from = start.ground ?? [thing.x, thing.y];
  }

  move(to: Press): void {
    if (!to.ground || !(this.#change || isDragged(this.#start, to))) return;
    this.#change = { by: [to.ground[0] - this.#from[0], to.ground[1] - this.#from[1]], turn: 0 };
  }

  get ghosts(): PlacedThing[] {
    return this.#change ? ghostsOf(this.#kit, this.#change) : [];
  }

  get middle(): Point | null {
    return this.#change && middleAfter(this.#kit, this.#change);
  }

  async end(): Promise<void> {
    const { chosen } = this.#kit;
    if (this.#change) await make(this.#kit, this.#change);
    // A click on one of several.
    else if (chosen.numbers.length > 1) chosen.choose([this.#thing.number]);
  }
}

/** A box drawn round things on the view. */
class Boxing implements Drag {
  box = $state.raw<Box | null>(null);
  readonly #kit: Kit;
  readonly #start: Press;

  constructor(kit: Kit, start: Press) {
    this.#kit = kit;
    this.#start = start;
  }

  move(to: Press): void {
    const { view } = this.#kit;
    const box = () => boxOf(onView(view, this.#start), onView(view, to));
    this.box = isDragged(this.#start, to) ? box() : null;
  }

  end(): void {
    const { chosen, drawn, view } = this.#kit;
    const { shiftKey, ctrlKey } = this.#start;
    const { things } = drawn;
    const { kinds } = view.layers;
    const found = this.box ? thingsInBox(things.values(), this.box, kinds, view.onCanvas()) : [];
    const before = shiftKey || ctrlKey ? chosen.numbers : [];
    chosen.choose([...new Set([...before, ...found])]);
  }
}
