import {
  type Arrangement,
  type ClipView,
  groundRules,
  type PlacedThing,
  part,
} from "../../bridge/index.ts";
import { type Corners, sidesOf } from "../choosing.ts";
import { rectangle } from "../groundTools.ts";
import type { Kit } from "../kit.ts";
import { cellsOf, isOn, keepsToGrid, snapped, stoodAt } from "../limits.ts";
import { isBarred, marked } from "../room.ts";
import {
  type Drag,
  type Hand,
  type Held,
  mostGhosts,
  type Point,
  type Press,
  type Spot,
} from "./hand.ts";

const messages = part("terrain");

/**
 * What was copied follows the mouse: a click puts it down, and with Shift the user goes on. The wheel with Ctrl turns it by
 * quarters.
 */
export class PasteHand implements Hand {
  readonly #kit: Kit;

  readonly #turn: (how: Arrangement) => void;

  /** @param turn Turns what follows the mouse. */
  constructor(kit: Kit, turn: (how: Arrangement) => void) {
    this.#kit = kit;
    this.#turn = turn;
  }

  wheel(notches: number, { ctrlKey }: Held): boolean {
    if (!ctrlKey) return false;
    for (let quarter = 0; quarter < Math.abs(notches) % 4; quarter++)
      this.#turn(notches > 0 ? "left" : "right");
    return true;
  }

  /** What is pasted, and where its middle goes; null when it does not show. */
  get #placed(): { clip: ClipView; at: Point } | null {
    const { clip, drawn, mouse } = this.#kit;
    const at = clip.pasted && pointFor(clip.pasted, mouse);
    if (!clip.pasted || !at || !drawn.scene) return null;
    return { clip: clip.pasted, at: toGrid(clip.pasted, middleOf(clip.pasted, at, drawn.scene)) };
  }

  get ghosts(): PlacedThing[] {
    const kit = this.#kit;
    const { room, tools, view } = kit;
    const { cliffs, heights, water } = tools.parts;
    const placed = this.#placed;
    if (!placed || !tools.parts.things) return [];
    const [left, bottom] = placed.at;
    const { edges } = view;
    // The core leaves out what would be off the map, and what has no room.
    const ghosts = placed.clip.things.flatMap((thing) => {
      const [x, y] = snapped([left + thing.x, bottom + thing.y], cellsOf(thing));
      return edges && !isOn(edges, { x, y }) ? [] : [stoodAt(view, thing, [x, y], thing.z)];
    });
    // Where more of the ground comes along than its tiles, its pathing is another then.
    const isOther = placed.clip.columns > 0 && (cliffs || heights || water);
    const stands = (ghost: PlacedThing) =>
      (isOther || !isBarred(kit, ghost)) && (tools.overlap || room.has(ghost));
    return marked(ghosts.slice(0, mostGhosts), stands);
  }

  get outlines() {
    const placed = this.#placed;
    if (!placed || placed.clip.columns === 0) return [];
    const { columns, rows } = placed.clip;
    return [rectangle(sidesOf(placed.at, columns, rows))];
  }

  press(at: Press): Drag | null {
    const { pasted } = this.#kit.clip;
    const point = pasted && pointFor(pasted, at);
    if (point) void this.#paste(pasted, point, at.shiftKey);
    return null;
  }

  async #paste({ things }: ClipView, [x, y]: Point, goesOn: boolean): Promise<void> {
    const { chosen, clip, inTurn, send, showKinds, tools } = this.#kit;
    const { overlaps, parts } = tools;
    if (!goesOn) clip.stop();
    await inTurn(async (held) => {
      const numbers = await send(() => messages.paste({ x, y, parts, ...overlaps }));
      if (!numbers || numbers.length === 0) return;
      showKinds(things.map(({ kind }) => kind));
      held.become(numbers);
      // They are what a copy or a cut takes now, and not a piece of the ground that was chosen before.
      chosen.area = null;
    });
  }
}

/** Where the mouse has a copy: one with ground goes by its outline, which lies on the water, and things alone stand on the ground. */
const pointFor = ({ columns }: ClipView, { ground, surface }: Spot): Point | null =>
  columns > 0 ? surface : ground;

/** Where the middle of a copy goes for the mouse at a point, as the core has it: with ground, the nearest that fits the corners. */
export function middleOf({ columns, rows }: ClipView, [x, y]: Point, map: Corners): Point {
  if (columns === 0) return [x, y];
  const { tileSize } = groundRules;
  const near = (value: number, start: number, count: number) => {
    const half = (count - 1) / 2;
    return start + (Math.round((value - start) / tileSize - half) + half) * tileSize;
  };
  return [near(x, map.left, columns), near(y, map.bottom, rows)];
}

/**
 * Where that middle comes to be for the things of a copy without ground, as the core has it (`TerrainClip.ToGrid`): all go as far as the
 * first of those that keep to the grid, so that they keep their places to each other.
 */
function toGrid({ columns, things }: ClipView, [x, y]: Point): Point {
  const first = columns === 0 && things.find(keepsToGrid);
  if (!first) return [x, y];
  const [nearX, nearY] = snapped([x + first.x, y + first.y], cellsOf(first));
  return [nearX - first.x, nearY - first.y];
}
