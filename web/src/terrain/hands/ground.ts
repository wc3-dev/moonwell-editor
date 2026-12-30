import { areaOf, areaOutline } from "../choosing.ts";
import type { Kit } from "../kit.ts";
import { pastEdge } from "./edge.ts";
import { type Drag, type Hand, isDragged, type Point, type Press } from "./hand.ts";

/** The Select Area tool: a drag chooses a piece of the map. */
export class GroundHand implements Hand {
  readonly #kit: Kit;

  constructor(kit: Kit) {
    this.#kit = kit;
  }

  get outlines() {
    const { chosen, drawn } = this.#kit;
    return drawn.scene && chosen.area ? [areaOutline(drawn.scene, chosen.area)] : [];
  }

  press(start: Press): Drag | null {
    const { chosen, drawn, view } = this.#kit;
    const { surface: from } = start;
    chosen.area = null;
    // The things of a paste.
    chosen.choose([]);
    if (!from) return null;
    /** Where the mouse is by now; null until it has gone far enough on the page. */
    let to: Point | null = null;
    return {
      move: (at) => {
        if (!to && !isDragged(start, at)) return;
        to = at.surface ?? pastEdge(view, to ?? from, at) ?? to;
        if (to && drawn.scene) chosen.area = areaOf(drawn.scene, from, to);
      },
      end: () => {},
    };
  }
}
