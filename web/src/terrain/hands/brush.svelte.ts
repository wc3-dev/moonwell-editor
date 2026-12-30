import { type Brush, type GroundTool, part } from "../../bridge/index.ts";
import type { Outline } from "../../mapView/index.ts";
import { brushOutline } from "../groundTools.ts";
import type { Kit } from "../kit.ts";
import { marked } from "../room.ts";
import { crossing, pastEdge } from "./edge.ts";
import { type Drag, type Hand, type Held, mostGhosts, type Press } from "./hand.ts";
import { Stroke } from "./stroke.ts";

const messages = part("terrain");

// The core takes what comes with one number for one stroke, a page's that was loaded again too, so they start at the time.
let strokes = Date.now();

/**
 * The tools for the ground, the cliffs and the water: a drag is a stroke of the brush, which does the opposite with Ctrl, and
 * smooths with Shift (mdlsvensson, 2026-12-27). The wheel makes the brush larger with Shift, and stronger with Ctrl. What the
 * stroke would take off the map as it leaves the ground shows red until it ends, as in World Editor.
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
    const { tools } = this.#kit;
    return tools.tool ? this.#around(tools.brush, tools.tool) : [];
  }

  /** What a brush covers where the mouse is. */
  #around(brush: Pick<Brush, "shape" | "size">, tool: GroundTool): Outline[] {
    const { drawn, mouse } = this.#kit;
    if (!drawn.scene || !mouse.surface) return [];
    return [brushOutline(brush, tool, mouse.surface, drawn.scene)];
  }

  press(at: Press): Drag | null {
    const { surface } = at;
    const { drawn, send, shows, tools, view } = this.#kit;
    const does = tools.stroke(at);
    if (!surface || !does) return null;
    const number = ++strokes;
    let going = $state.raw<readonly number[]>([]);
    const stroke = new Stroke(
      surface,
      async (points, last) => {
        const barred = await send(() => messages.stroke({ stroke: number, ...does, points, last }));
        // They stay red until the view is without them.
        if (barred && !last) going = barred;
        return barred;
      },
      (from, to) => {
        const past = pastEdge(view, from, to);
        return past && view.edges && crossing(view.edges, from, past);
      },
    );
    const around = () => this.#around(does.brush, does.tool);
    const ghosts = () => {
      const things = going.flatMap((each) => drawn.things.get(each) ?? []).filter(shows);
      return marked(things.slice(0, mostGhosts), () => false);
    };
    return {
      get ghosts() {
        return ghosts();
      },
      // The brush can be set otherwise meanwhile, which counts from the next stroke on.
      get outlines() {
        return around();
      },
      move: (to) => stroke.move(to),
      end: async () => {
        await stroke.end();
        if (going.length > 0) await drawn.caughtUp();
      },
      drop: () => void stroke.end(),
    };
  }
}
