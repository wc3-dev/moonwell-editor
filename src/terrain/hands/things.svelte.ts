import type { PlacedThing } from "../../bridge/index.ts";
import { type Change, fits, ghostsOf, make, middleAfter } from "../change.ts";
import { type Box, thingsInBox, toggled } from "../choosing.ts";
import { moveOf } from "../gizmo.ts";
import type { Kit } from "../kit.ts";
import { Boxing } from "./boxing.svelte.ts";
import { type Drag, type Hand, isDragged, type Point, type Press } from "./hand.ts";

/**
 * The Select tool: a click chooses one, and with Shift or Ctrl adds it or takes it out. A drag from the
 * ground chooses those in a box, and a drag of one that is chosen moves all that are, as their gizmo does. With Shift it leaves
 * them, and moves copies of them (mdlsvensson, 2026-12-27).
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
    if (thing) return this.pressThing(thing, at);
    return new Boxing(view, at, (box) => this.#choose(at, box));
  }

  pressThing(thing: PlacedThing, at: Press): Drag | null {
    const { chosen } = this.#kit;
    const toggle = () => chosen.choose(toggled(chosen.numbers, [thing.number]));
    const was = chosen.numbers.includes(thing.number);
    if (at.ctrlKey) {
      toggle();
      return null;
    }
    if (at.shiftKey) {
      if (!was) toggle();
      // One that was chosen goes from the others only once it is clear that this is no drag.
      return new Carrying(this.#kit, thing, at, true, () => was && toggle());
    }
    if (!was) chosen.choose([thing.number]);
    return new Carrying(this.#kit, thing, at, false, () => {
      // It may be one of several.
      if (chosen.numbers.length > 1) chosen.choose([thing.number]);
    });
  }

  /** Chooses the things in a box, or none without one; with Shift or Ctrl beside those chosen before. */
  #choose({ shiftKey, ctrlKey }: Press, box: Box | null): void {
    const { chosen, drawn, shows, view } = this.#kit;
    const found = box ? thingsInBox(drawn.things.values(), box, shows, view.onCanvas()) : [];
    const before = shiftKey || ctrlKey ? chosen.numbers : [];
    chosen.choose([...new Set([...before, ...found])]);
  }
}

/**
 * The things chosen, or copies of them, follow the mouse, once it has gone some way. Where there is no room for them they stay at
 * the last place that had some.
 */
class Carrying implements Drag {
  /** How far they are carried; null before that. */
  #change = $state.raw<Change | null>(null);
  readonly #kit: Kit;
  readonly #start: Press;
  readonly #from: Point;
  readonly #copies: boolean;
  readonly #clicked: () => void;

  /**
   * @param copies Whether copies of them go, and they stay.
   * @param clicked Is told when the button is let go where it went down.
   */
  constructor(kit: Kit, thing: PlacedThing, start: Press, copies: boolean, clicked: () => void) {
    this.#kit = kit;
    this.#start = start;
    this.#from = start.ground ?? [thing.x, thing.y];
    this.#copies = copies;
    this.#clicked = clicked;
  }

  move(to: Press): void {
    if (!to.ground || !(this.#change || isDragged(this.#start, to))) return;
    this.#change ??= { by: [0, 0], turn: 0 };
    const change = { ...moveOf(this.#from, to.ground, to.ctrlKey), copies: this.#copies };
    if (fits(this.#kit, change)) this.#change = change;
  }

  get ghosts(): PlacedThing[] {
    return this.#change ? ghostsOf(this.#kit, this.#change) : [];
  }

  get middle(): Point | null {
    return this.#change && middleAfter(this.#kit, this.#change);
  }

  async end(): Promise<void> {
    if (this.#change) await make(this.#kit, this.#change);
    else this.#clicked();
  }
}
