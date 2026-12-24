import { type CameraMark, part, type RegionMark } from "../../bridge/index.ts";
import { cameraAt, type Outline, regionAt } from "../../mapView/index.ts";
import { circle, rectangle } from "../groundTools.ts";
import type { Kit } from "../kit.ts";
import type { Drag, Hand, Point, Press } from "./hand.ts";

const messages = part("terrain");

/** Left, bottom, right and top. */
type Edges = readonly [number, number, number, number];

/** How far a mark is dragged at least, in the map's units. */
const leastMove = 16;

/**
 * The tools for regions and cameras. A drag on the ground draws a region, one of a region moves it, and one of the chosen
 * region's corner gives it another size. A drag of a camera's cross moves what it looks at.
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

  press({ ground }: Press): Drag | null {
    const { chosen, drawn, tools } = this.#kit;
    const { scene } = drawn;
    if (!ground || !scene) return null;
    if (tools.group === "cameras") {
      const camera = cameraAt(scene.cameras, ...ground, this.#reach(96, 12));
      chosen.mark = camera && { kind: "camera", number: camera.number };
      return camera && this.#moveCamera(camera, ground);
    }
    const corner = chosen.region && this.#cornerAcross(chosen.region, ground);
    if (chosen.region && corner) {
      return this.#shape(chosen.region.number, ground, (to) => [...corner, ...to]);
    }
    const region = regionAt(scene.regions, ...ground);
    chosen.mark = region && { kind: "region", number: region.number };
    if (!region) return this.#shape(null, ground, (to) => [...ground, ...to]);
    const { left, bottom, right, top } = region;
    return this.#shape(region.number, ground, ([x, y]) => {
      const [dx, dy] = [x - ground[0], y - ground[1]];
      return [left + dx, bottom + dy, right + dx, top + dy];
    });
  }

  /** The corner across from the one of a region that is at a point; null when none is. */
  #cornerAcross({ left, bottom, right, top }: RegionMark, [x, y]: Point): Point | null {
    const reach = this.#reach(48, 10);
    const corners = [
      [left, bottom, right, top],
      [right, bottom, left, top],
      [left, top, right, bottom],
      [right, top, left, bottom],
    ] as const;
    const near = corners.find(([cx, cy]) => Math.hypot(x - cx, y - cy) <= reach);
    return near ? [near[2], near[3]] : null;
  }

  /** A drag that gives a region other edges, or draws a new one when it has no number. */
  #shape(number: number | null, from: Point, edgesAt: (to: Point) => Edges): Drag {
    const { chosen, send } = this.#kit;
    return follow(
      from,
      (to) => rectangle(edgesAt(to)),
      async (to) => {
        const [left, bottom, right, top] = edgesAt(to);
        const made = await send(() => messages.setRegion({ number, left, bottom, right, top }));
        if (made !== undefined) chosen.mark = { kind: "region", number: made };
      },
    );
  }

  #moveCamera({ number }: CameraMark, from: Point): Drag {
    const { send } = this.#kit;
    return follow(
      from,
      (to) => circle(to, 64),
      ([x, y]) => void send(() => messages.setCamera({ number, x, y })),
    );
  }
}

/** A drag that shows an outline where the mouse is, and does something there in the end if it has gone some way. */
function follow(from: Point, outline: (to: Point) => Outline, done: (to: Point) => void): Drag {
  let to = $state.raw<Point>(from);
  const outlines = $derived(to === from ? [] : [outline(to)]);
  return {
    get outlines() {
      return outlines;
    },
    move: ({ ground }) => {
      to = ground ?? to;
    },
    end: () => {
      if (Math.hypot(to[0] - from[0], to[1] - from[1]) >= leastMove) done(to);
    },
  };
}
