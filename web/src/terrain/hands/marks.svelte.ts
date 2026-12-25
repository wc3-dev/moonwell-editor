import { type CameraMark, part, type RegionMark } from "../../bridge/index.ts";
import { cameraAt, type Outline, regionAt } from "../../mapView/index.ts";
import { circle, rectangle } from "../groundTools.ts";
import type { Kit } from "../kit.ts";
import { type Drag, type Hand, isDragged, type Point, type Press } from "./hand.ts";

const messages = part("terrain");

/** Left, bottom, right and top. */
type Edges = readonly [number, number, number, number];

/** How far a mark is dragged at least, in the map's units. */
const leastMove = 16;

/**
 * The tools for regions and cameras. A drag on the ground draws a region, one of a region moves it, and one of the chosen
 * region's corner gives it another size. A drag of a camera's cross moves what it looks at. While regions or cameras do not
 * show, none is found under the mouse.
 */
export class MarksHand implements Hand {
  readonly #kit: Kit;

  constructor(kit: Kit) {
    this.#kit = kit;
  }

  /** So many of the map's units, but at least so many pixels on the view. */
  #reach(units: number, pixels: number): number {
    return Math.max(units, this.#kit.view.unitsPerPixel() * pixels);
  }

  press(at: Press): Drag | null {
    const { ground } = at;
    const { chosen, drawn, tools, view } = this.#kit;
    if (!ground || !drawn.scene) return null;
    const cameras = view.layers.cameras ? drawn.scene.cameras : [];
    const regions = view.layers.regions ? drawn.scene.regions : [];
    if (tools.group === "cameras") {
      const camera = cameraAt(cameras, ...ground, this.#reach(96, 12));
      chosen.mark = camera && { kind: "camera", number: camera.number };
      return camera && this.#moveCamera(camera, at);
    }
    const held = regions.find(({ number }) => number === chosen.region?.number);
    const corner = held && this.#cornerAcross(held, ground);
    if (corner) return this.#shape(held.number, at, (to) => [...corner, ...to]);
    const region = regionAt(regions, ...ground);
    chosen.mark = region && { kind: "region", number: region.number };
    if (!region) return this.#shape(null, at, (to) => [...ground, ...to]);
    const { left, bottom, right, top } = region;
    return this.#shape(region.number, at, ([x, y]) => {
      const [dx, dy] = [x - ground[0], y - ground[1]];
      return [left + dx, bottom + dy, right + dx, top + dy];
    });
  }

  /**
   * The corner across from the one of a region that is at a point; null when none is. Inside the region, a corner reaches no
   * further than a quarter of its shorter side, so that a small one can be moved too.
   */
  #cornerAcross({ left, bottom, right, top }: RegionMark, [x, y]: Point): Point | null {
    const inside = x > left && x < right && y > bottom && y < top;
    const room = inside ? Math.min(right - left, top - bottom) / 4 : Number.POSITIVE_INFINITY;
    const reach = Math.min(this.#reach(48, 10), room);
    const corners: { corner: Point; across: Point }[] = [
      { corner: [left, bottom], across: [right, top] },
      { corner: [right, bottom], across: [left, top] },
      { corner: [left, top], across: [right, bottom] },
      { corner: [right, top], across: [left, bottom] },
    ];
    const [near] = corners
      .map(({ corner: [cx, cy], across }) => ({ away: Math.hypot(x - cx, y - cy), across }))
      .toSorted((a, b) => a.away - b.away);
    return near && near.away <= reach ? near.across : null;
  }

  /** A drag that gives a region other edges, or draws a new one when it has no number. */
  #shape(number: number | null, start: Press, edgesAt: (to: Point) => Edges): Drag {
    const { chosen, send } = this.#kit;
    return follow(
      start,
      (to) => rectangle(edgesAt(to)),
      async (to) => {
        const [left, bottom, right, top] = edgesAt(to);
        const made = await send(() => messages.setRegion({ number, left, bottom, right, top }));
        if (made !== undefined) chosen.mark = { kind: "region", number: made };
      },
    );
  }

  #moveCamera({ number }: CameraMark, start: Press): Drag {
    const { send } = this.#kit;
    return follow(
      start,
      (to) => circle(to, 64),
      ([x, y]) => void send(() => messages.setCamera({ number, x, y })),
    );
  }
}

/**
 * A drag that shows an outline where the mouse is, and does something there in the end if it has gone some way: over the map,
 * and on the page too, where a slip of the mouse in a click can be a long way over a map that is seen from far away.
 */
function follow(start: Press, outline: (to: Point) => Outline, done: (to: Point) => void): Drag {
  /** Where the mouse is by now; null until it has gone far enough on the page. */
  let to = $state.raw<Point | null>(null);
  const outlines = $derived(to ? [outline(to)] : []);
  return {
    get outlines() {
      return outlines;
    },
    move: (at) => {
      if (at.ground && (to || isDragged(start, at))) to = at.ground;
    },
    end: () => {
      const { ground: from } = start;
      if (to && from && Math.hypot(to[0] - from[0], to[1] - from[1]) >= leastMove) done(to);
    },
  };
}
