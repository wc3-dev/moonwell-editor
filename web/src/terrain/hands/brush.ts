import { part } from "../../bridge/index.ts";
import { brushOutline, groundTools } from "../groundTools.ts";
import type { Kit } from "../kit.ts";
import type { Drag, Hand, Press } from "./hand.ts";
import { Stroke } from "./stroke.ts";

const messages = part("terrain");

// The core takes what comes with one number for one stroke, a page's that was loaded again too, so they start at the time.
let strokes = Date.now();

/** The tools for the ground, the cliffs and the water: a drag is a stroke of the brush, turned round with Shift. */
export class BrushHand implements Hand {
  readonly #kit: Kit;

  constructor(kit: Kit) {
    this.#kit = kit;
  }

  get outlines() {
    const { drawn, mouse, tools } = this.#kit;
    if (!drawn.scene || !mouse.ground || !tools.tool) return [];
    return [brushOutline(tools, tools.tool, mouse.ground, drawn.scene)];
  }

  press({ ground, shiftKey }: Press): Drag | null {
    const { send, tools } = this.#kit;
    const does = tools.stroke(shiftKey);
    if (!ground || !does) return null;
    const stroke = ++strokes;
    const pace = {
      apart: Math.max(32, tools.size * 32),
      repeats: groundTools[does.tool].repeats === true,
    };
    return new Stroke(ground, pace, (points) =>
      send(() => messages.stroke({ stroke, ...does, points })),
    );
  }
}
