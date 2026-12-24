import { type PlacedThing, part } from "../../bridge/index.ts";
import { type Box, boxOf, thingsInBox, toggled } from "../choosing.ts";
import type { Kit } from "../kit.ts";
import {
  type Drag,
  type Hand,
  isDragged,
  mostGhosts,
  movedTo,
  type Point,
  type Press,
} from "./hand.ts";

const messages = part("terrain");

/**
 * The Select tools for placed things: a click chooses one, and with Shift or Ctrl adds it or takes it out. A drag from the
 * ground chooses those in a box, and a drag of one that is chosen moves all that are.
 */
export class ThingsHand implements Hand {
  readonly #kit: Kit;

  constructor(kit: Kit) {
    this.#kit = kit;
  }

  press(at: Press): Drag | null {
    const thing = this.#kit.view.under(at)?.thing;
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
  #by = $state.raw<Point | null>(null);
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
    if (!to.ground || !(this.#by || isDragged(this.#start, to))) return;
    this.#by = [to.ground[0] - this.#from[0], to.ground[1] - this.#from[1]];
  }

  get ghosts(): PlacedThing[] {
    const { chosen, view } = this.#kit;
    const by = this.#by;
    if (!by) return [];
    return chosen.things
      .slice(0, mostGhosts)
      .map((thing) => movedTo(view, thing, [thing.x + by[0], thing.y + by[1]]));
  }

  end(): void {
    const { chosen, send } = this.#kit;
    const by = this.#by;
    if (by) {
      const things = chosen.things.map(({ number, x, y }) => ({
        number,
        x: x + by[0],
        y: y + by[1],
      }));
      void send(() => messages.move({ things }));
    } else if (chosen.numbers.length > 1) {
      // A click on one of several.
      chosen.choose([this.#thing.number]);
    }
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
    const { left, top } = this.#kit.view.canvas.getBoundingClientRect();
    const onView = ({ clientX, clientY }: Press): [number, number] => [
      clientX - left,
      clientY - top,
    ];
    this.box = isDragged(this.#start, to) ? boxOf(onView(this.#start), onView(to)) : null;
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
