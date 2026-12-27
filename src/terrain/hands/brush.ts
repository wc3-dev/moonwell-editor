import { part } from "../../bridge/index.ts";
import { brushOutline } from "../groundTools.ts";
import type { Kit } from "../kit.ts";
import type { Drag, Hand, Held, Press } from "./hand.ts";
import { Stroke } from "./stroke.ts";

const messages = part("terrain");

// The core takes what comes with one number for one stroke, a page's that was loaded again too, so they start at the time.
let strokes = Date.now();

/**
 * The tools for the ground, the cliffs and the water: a drag is a stroke of the brush, which does the opposite with Ctrl, and
 * smooths with Shift (mdlsvensson, 2026-12-27). The wheel makes the brush larger with Shift, and stronger with Ctrl.
 */
export class BrushHand implements Hand {
  readonly #kit: Kit;

  readonly #strengthen: (by: number) => void;

  /** @param strengthen Makes the brush stronger, or weaker below 0. */
  constructor(kit: Kit, strengthen: (by: number) => void) {
    this.#kit = kit;
    this.#strengthen = strengthen;
  }

  wheel(notches: number, { shiftKey }: Held): boolean {
    const { tools } = this.#kit;
    if (shiftKey) tools.growBrush(notches);
    else if (tools.hasStrength) this.#strengthen(notches);
    else return false;
    return true;
  }

  get outlines() {
    const { drawn, mouse, tools } = this.#kit;
    if (!drawn.scene || !mouse.ground || !tools.tool) return [];
    return [brushOutline(tools.brush, tools.tool, mouse.ground, drawn.scene)];
  }

  press(at: Press): Drag | null {
    const { ground } = at;
    const { send, tools } = this.#kit;
    const does = tools.stroke(at);
    if (!ground || !does) return null;
    const stroke = ++strokes;
    return new Stroke(ground, (points) => send(() => messages.stroke({ stroke, ...does, points })));
  }
}
