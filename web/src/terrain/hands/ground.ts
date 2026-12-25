import { areaOf, areaOutline } from "../choosing.ts";
import type { Kit } from "../kit.ts";
import type { Drag, Hand, Press } from "./hand.ts";

/** The Select tools for the ground: a drag chooses a piece of it. */
export class GroundHand implements Hand {
  readonly #kit: Kit;

  constructor(kit: Kit) {
    this.#kit = kit;
  }

  get outlines() {
    const { chosen, drawn } = this.#kit;
    return drawn.scene && chosen.area ? [areaOutline(drawn.scene, chosen.area)] : [];
  }

  press({ ground: from }: Press): Drag | null {
    const { chosen, drawn } = this.#kit;
    chosen.area = null;
    // The things of a paste.
    chosen.choose([]);
    if (!from) return null;
    return {
      move: ({ ground }) => {
        if (ground && drawn.scene) chosen.area = areaOf(drawn.scene, from, ground);
      },
      end: () => {},
    };
  }
}
