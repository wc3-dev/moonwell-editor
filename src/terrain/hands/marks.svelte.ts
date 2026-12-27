import { type CameraMark, part, type RegionMark, toolRules } from "../../bridge/index.ts";
import {
  cameraAt,
  type Mark,
  type Outline,
  type RegionShape,
  regionAt,
  regionParts,
} from "../../mapView/index.ts";
import { around } from "../change.ts";
import { type Box, rectBetween, regionsInBox, toggled } from "../choosing.ts";
import { circle } from "../groundTools.ts";
import type { Kit } from "../kit.ts";
import { Boxing } from "./boxing.svelte.ts";
import { type Drag, type Hand, isDragged, type Point, type Press } from "./hand.ts";

const messages = part("terrain");
const { regionGrid } = toolRules;

/** Left, bottom, right and top. */
type Edges = readonly [number, number, number, number];

/** The side of a region that is taken hold of each way: -1 the left or bottom one, 1 the right or top one, 0 neither. */
type Grip = readonly [across: number, up: number];
type Held = { region: RegionMark; grip: Grip };

/** How far a camera is dragged at least, in the map's units. */
const leastMove = 16;

/** The nearest line of the grid regions lie on. */
const onGrid = (value: number): number => Math.round(value / regionGrid) * regionGrid;

/** How far the mouse has gone over the ground from a point, on that grid. */
const gridStep = (from: Point, to: Point): Point => [
  onGrid(to[0] - from[0]),
  onGrid(to[1] - from[1]),
];

/** The mouse's pointer over a side or corner, by its way on the view in eighths of a turn from right. */
const resizes = ["ew-resize", "nesw-resize", "ns-resize", "nwse-resize"] as const;

/**
 * The tools for regions and cameras. A drag on the ground draws a region, one of a region moves it with the others chosen, and
 * one of its border or a corner gives it another size. With Shift or Ctrl a drag draws a box round regions to choose them too,
 * and a click adds one or takes it out. A drag of a camera's cross moves what it looks at. While regions or cameras do not
 * show, none is found under the mouse.
 *
 * The Select tools choose and move them too (`at`, `carry`), a region by its border, as there is room for other things in it.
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

  /** The regions that show. */
  get #regions(): readonly RegionMark[] {
    const { drawn, view } = this.#kit;
    return view.layers.regions ? (drawn.scene?.regions ?? []) : [];
  }

  /** The pointer says what a drag of the region under the mouse does. */
  get cursor(): string {
    const { mouse, tools, view } = this.#kit;
    const held = tools.group === "regions" && mouse.ground && this.#regionAt(mouse.ground);
    if (!held) return "";
    const [across, up] = held.grip;
    if (across === 0 && up === 0) return "move";
    const eighths = Math.round((Math.atan2(up, across) + view.camera.yaw) / (Math.PI / 4));
    return resizes[((eighths % 4) + 4) % 4] ?? "";
  }

  press(at: Press): Drag | null {
    const { ground } = at;
    const { chosen, drawn, tools, view } = this.#kit;
    if (!drawn.scene) return null;
    if (tools.group === "regions") return this.#pressRegions(at);
    const cameras = view.layers.cameras ? drawn.scene.cameras : [];
    const camera = ground && cameraAt(cameras, ...ground, this.#reach(96, 12));
    if (ground) chosen.mark = camera && { kind: "camera", number: camera.number };
    return camera && ground && this.#moveCamera(camera, ground, at);
  }

  /** What the Select tools find at a point of the ground: the cross of a camera, or the border of a region. */
  at([x, y]: Point): Mark | null {
    const { chosen, drawn, view } = this.#kit;
    const cameras = view.layers.cameras ? (drawn.scene?.cameras ?? []) : [];
    const camera = cameraAt(cameras, x, y, this.#reach(48, 10));
    if (camera) return { kind: "camera", number: camera.number };
    const found = this.#regions.filter((region) =>
      this.#gripOf(region, [x, y], true)?.some((side) => side !== 0),
    );
    // Where borders lie on each other, one that is chosen comes first, and then the smallest.
    const [region] = found.sort(
      (one, other) =>
        Number(chosen.regions.includes(other)) - Number(chosen.regions.includes(one)) ||
        areaOf(one) - areaOf(other),
    );
    return region ? { kind: "region", number: region.number } : null;
  }

  /**
   * A drag that moves the regions or the camera chosen; null with none.
   * @param from Where the mouse, or what stands for it, is on the ground.
   * @param clicked What it does when the mouse has not gone some way on the page.
   */
  carry(from: Point, start: Press, clicked?: () => void): Drag | null {
    const { camera, regions } = this.#kit.chosen;
    if (camera) return this.#moveCamera(camera, from, start);
    return regions.length > 0 ? this.#moveRegions(from, start, clicked) : null;
  }

  #pressRegions(at: Press): Drag | null {
    const { chosen, view } = this.#kit;
    if (at.shiftKey || at.ctrlKey) return new Boxing(view, at, (box) => this.#choose(at, box));
    const { ground } = at;
    if (!ground) return null;
    const held = this.#regionAt(ground);
    if (!held) {
      chosen.mark = null;
      return this.#draw(ground, at);
    }
    const { region } = held;
    const { regions } = chosen;
    if (regions.length > 1 && regions.includes(region)) {
      return this.#moveRegions(ground, at, () => {
        chosen.mark = { kind: "region", number: region.number };
      });
    }
    chosen.mark = { kind: "region", number: region.number };
    return held.grip.some((side) => side !== 0)
      ? this.#shape(held, ground, at)
      : this.#moveRegions(ground, at);
  }

  /** Has the regions in a box chosen too; without one, the region that was clicked comes to them or goes from them. */
  #choose({ ground }: Press, box: Box | null): void {
    const { chosen, view } = this.#kit;
    const before = chosen.regions.map(({ number }) => number);
    if (box) {
      const onCanvas = view.onCanvas();
      const found = regionsInBox(this.#regions, box, (x, y) => onCanvas(x, y, view.groundAt(x, y)));
      chosen.chooseRegions([...new Set([...before, ...found])]);
      return;
    }
    const region = ground && regionAt(this.#regions, ...ground);
    if (region) chosen.chooseRegions(toggled(before, [region.number]));
  }

  /**
   * The region at a point, and which of its sides are there. The one chosen comes first where its border is, which can be taken
   * hold of from a little outside it too. Several that are chosen are only moved.
   */
  #regionAt(point: Point): Held | null {
    const { regions, region: chosen } = this.#kit.chosen;
    const shown = this.#regions;
    const held = chosen && shown.includes(chosen) ? this.#gripOf(chosen, point, true) : null;
    if (chosen && held?.some((side) => side !== 0)) return { region: chosen, grip: held };
    const region = regionAt(shown, ...point);
    if (!region) return null;
    const several = regions.length > 1 && regions.includes(region);
    return { region, grip: (!several && this.#gripOf(region, point, false)) || [0, 0] };
  }

  /**
   * The sides of a region at a point, as they are drawn: a corner's two, or that of its border; null for a point off it. From far
   * away they reach some pixels.
   */
  #gripOf(region: RegionMark, [x, y]: Point, outside: boolean): Grip | null {
    const { left, bottom, right, top } = region;
    const out = outside ? this.#reach(regionParts.border, 8) : 0;
    if (x < left - out || x > right + out || y < bottom - out || y > top + out) return null;
    const side = (from: number, to: number, at: number, reach: number): number => {
      const deep = Math.min(reach, (to - from) * regionParts.share);
      if (at < from + deep) return -1;
      return at > to - deep ? 1 : 0;
    };
    const sides = (reach: number) =>
      [side(left, right, x, reach), side(bottom, top, y, reach)] as const;
    const corner = sides(this.#reach(regionParts.corner, 10));
    if (corner[0] !== 0 && corner[1] !== 0) return corner;
    return sides(this.#reach(regionParts.border, 8));
  }

  /** A drag that draws a new region. */
  #draw(from: Point, start: Press): Drag {
    const edges = (to: Point): Edges => [onGrid(from[0]), onGrid(from[1]), ...cornerOf(from, to)];
    return follow(start, {
      regions: (to) => [shapeOf(drawn, edges(to))],
      done: (to) => this.#set(null, edges(to)),
    });
  }

  /** A drag that moves the sides of a region that are held. */
  #shape({ region, grip: [across, up] }: Held, from: Point, start: Press): Drag {
    const { number, left, bottom, right, top } = region;
    const edges = (to: Point): Edges => {
      const [x, y] = gridStep(from, to);
      return [
        across < 0 ? apart(right, stepped(left, x), -1) : left,
        up < 0 ? apart(top, stepped(bottom, y), -1) : bottom,
        across > 0 ? apart(left, stepped(right, x), 1) : right,
        up > 0 ? apart(bottom, stepped(top, y), 1) : top,
      ];
    };
    const before = [left, bottom, right, top];
    return follow(start, {
      cursor: this.cursor,
      regions: (to) => [shapeOf(region, edges(to))],
      done: (to) => {
        const after = edges(to);
        return after.some((edge, at) => edge !== before[at]) && this.#set(number, after);
      },
    });
  }

  /** A drag that moves all the regions chosen as they are: one can lie beside the grid, as another program put it. */
  #moveRegions(from: Point, start: Press, clicked?: () => void): Drag {
    const { chosen, marks } = this.#kit;
    const { regions } = chosen;
    const middle = middleOfMarks(regions);
    return follow(start, {
      cursor: "move",
      middle: (to) => {
        const [x, y] = gridStep(from, to);
        return [middle[0] + x, middle[1] + y];
      },
      regions: (to) => {
        const [x, y] = gridStep(from, to);
        return regions.map((region) => {
          const { left, bottom, right, top } = region;
          return shapeOf(region, [left + x, bottom + y, right + x, top + y]);
        });
      },
      done: (to) => marks.move(gridStep(from, to)),
      clicked,
    });
  }

  /** Gives a region these edges, or makes one of them when it has no number. */
  async #set(number: number | null, [left, bottom, right, top]: Edges): Promise<void> {
    const { chosen, drawn, inTurn, send } = this.#kit;
    await inTurn(async () => {
      const made = await send(() => messages.setRegion({ number, left, bottom, right, top }));
      if (made === undefined) return;
      chosen.mark = { kind: "region", number: made };
      await drawn.caughtUp();
    });
  }

  #moveCamera({ number }: CameraMark, from: Point, start: Press): Drag {
    const { edit, inTurn } = this.#kit;
    return follow(start, {
      outline: (to) => [circle(to, 64)],
      middle: (to) => to,
      done: async ([x, y]) => {
        if (Math.hypot(x - from[0], y - from[1]) < leastMove) return;
        await inTurn(() => edit(() => messages.setCamera({ number, x, y })));
      },
    });
  }
}

const areaOf = ({ left, bottom, right, top }: RegionMark) => (right - left) * (top - bottom);

/** The middle of the box around some regions. */
export function middleOfMarks(regions: readonly RegionMark[]): Point {
  const box = around(
    regions.flatMap(({ left, bottom, right, top }) => [
      { x: left, y: bottom },
      { x: right, y: top },
    ]),
  );
  return [(box.left + box.right) / 2, (box.bottom + box.top) / 2];
}

/** A region as it is drawn, before the core has given it its number and colour. */
const drawn = { number: -1, color: 0xffffff };

/** A region with other edges, whichever of two across from each other is the first. */
const shapeOf = (
  { number, color }: Pick<RegionShape, "number" | "color">,
  edges: Edges,
): RegionShape => ({ number, color, ...rectBetween(...edges) });

/** An edge that is dragged so far: on the grid, but where it was while it has not moved. */
const stepped = (edge: number, by: number): number => (by === 0 ? edge : onGrid(edge + by));

/** An edge of a region, kept at least a cell to one side of the edge across from it when both would be one. */
const apart = (across: number, edge: number, side: number): number =>
  edge === across ? across + side * regionGrid : edge;

/** The corner of a new region where the mouse is, on the grid. */
function cornerOf(from: Point, to: Point): Point {
  const edge = (start: number, end: number): number =>
    apart(onGrid(start), onGrid(end), end < start ? -1 : 1);
  return [edge(from[0], to[0]), edge(from[1], to[1])];
}

/** What a drag shows where the mouse is, and does there in the end, which may take a while. */
type Does = {
  outline?(to: Point): readonly Outline[];
  regions?(to: Point): readonly RegionShape[];
  middle?(to: Point): Point;
  done(to: Point): unknown;
  /** What it does when the mouse has not gone some way on the page. */
  clicked?: (() => void) | undefined;
  cursor?: string;
};

function follow(start: Press, { outline, regions, middle, done, clicked, cursor }: Does): Drag {
  /** Where the mouse is by now; null until it has gone far enough on the page. */
  let to = $state.raw<Point | null>(null);
  const outlines = $derived(to ? outline?.(to) : undefined);
  const shapes = $derived(to ? regions?.(to) : undefined);
  return {
    cursor,
    get outlines() {
      return outlines;
    },
    get regions() {
      return shapes;
    },
    get middle() {
      return (to && middle?.(to)) ?? null;
    },
    move: (at) => {
      if (at.ground && (to || isDragged(start, at))) to = at.ground;
    },
    end: () => (to ? done(to) : clicked?.()),
  };
}
