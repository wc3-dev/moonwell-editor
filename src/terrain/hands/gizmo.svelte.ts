import type { PlacedThing } from "../../bridge/index.ts";
import type { MapView } from "../../mapView/index.ts";
import {
  axesOf,
  type Change,
  fits,
  ghostsOf,
  make,
  middleAfter,
  middleOf,
  type Sizing,
} from "../change.ts";
import {
  type GizmoLook,
  type GizmoMode,
  type GizmoPart,
  type GizmoShape,
  gripAlong,
  gripOnLevel,
  holdRing,
  isHandle,
  isRing,
  moveOf,
  type Pivot,
  partAt,
  riseOf,
  shapeOf,
  sizeOf,
  type Turning,
  timesOf,
  wayOf,
} from "../gizmo.ts";
import type { Kit } from "../kit.ts";
import { type Drag, onView, type Point, type Press } from "./hand.ts";

/** What has become of the things with the mouse somewhere; null for no other than before. */
type Follow = (to: Press) => Change | null;

/**
 * The gizmo that moves, turns or sizes the things chosen (gizmo.ts), by the tool in hand. It has the mouse before what is under
 * it.
 */
export class Gizmo {
  readonly #kit: Kit;
  readonly #tool: () => GizmoMode | null;

  /** @param tool What the tool in hand does with a gizmo; null for one that has none. */
  constructor(kit: Kit, tool: () => GizmoMode | null) {
    this.#kit = kit;
    this.#tool = tool;
  }

  /** What it does to the things chosen; null while it is not there. Only doodads and destructables have a size to set. */
  readonly #mode: GizmoMode | null = $derived.by(() => {
    const { chosen } = this.#kit;
    const mode = this.#tool();
    const has = mode === "scale" ? chosen.doodads.length > 0 : chosen.things.length > 0;
    return has ? mode : null;
  });

  /** Its middle, that of the things, with which it goes while they are moved; null while it is not there. */
  readonly #pivot: Pivot | null = $derived.by(() => {
    const { chosen, mouse, pictures, view } = this.#kit;
    if (!this.#mode) return null;
    // Where the middle of a model is, is known once it has loaded.
    void pictures;
    const { drag, shows } = mouse;
    // A ring stays under the mouse, whatever turns in it, and so does a handle.
    if (drag instanceof Pull && (isRing(drag.part) || isHandle(drag.part))) return drag.pivot;
    const ghosts = (shows?.middle && shows.ghosts) || [];
    const things = ghosts.length > 0 ? ghosts : chosen.things;
    const [first] = things;
    if (first && chosen.things.length === 1) return view.middleOf(first);
    return [...(shows?.middle ?? middleOf(chosen.things)), heightOf(view, things)];
  });

  /** Whether it is on what is chosen. */
  readonly isThere: boolean = $derived(this.#pivot !== null);

  /** Its parts, and how they are; null while it is not there. */
  readonly #look: GizmoLook | null = $derived.by(() => {
    const { chosen, drawn, mouse } = this.#kit;
    const drag = mouse.drag instanceof Pull ? mouse.drag : null;
    const { length } = chosen.doodads;
    switch (this.#mode) {
      case "move":
        // What stands on the ground, such as a unit, does not leave it.
        return { mode: "move", rises: length === chosen.things.length };
      case "rotate": {
        // Only doodads and destructables can tilt, and only in a map whose file has room for it.
        const tilts = drawn.scene?.tilts === true && length > 0;
        return { mode: "rotate", tilts, turning: drag?.turning ?? null };
      }
      case "scale": {
        // Each has axes of its own; the first one's show.
        const first = chosen.things.find(({ number }) => chosen.doodads.includes(number));
        return { mode: "scale", axes: first ? axesOf(first) : [], size: drag?.size ?? null };
      }
      default:
        return null;
    }
  });

  /** Where its parts are on the view; null while it is not there. */
  readonly shape: GizmoShape | null = $derived.by(() => {
    const { seen, view } = this.#kit;
    const { clientWidth, clientHeight } = view.canvas;
    // What is seen is another each time the camera moves, or the view gets another size.
    if (!this.#pivot || !this.#look || seen.length === 0 || clientWidth * clientHeight === 0) {
      return null;
    }
    return shapeOf(view, this.#pivot, this.#look);
  });

  /** The part that is dragged; null for none. */
  get held(): GizmoPart | null {
    const { drag } = this.#kit.mouse;
    return drag instanceof Pull ? drag.part : null;
  }

  /** The part under the mouse; null for none, and while something is dragged. */
  readonly over: GizmoPart | null = $derived.by(() => {
    const { mouse, view } = this.#kit;
    return this.shape && mouse.at && !mouse.drag
      ? partAt(this.shape, onView(view, mouse.at))
      : null;
  });

  /** The button goes down: what follows the mouse if it is on a part, else nothing. */
  press(at: Press): Drag | null {
    const { view } = this.#kit;
    const pivot = this.#pivot;
    const part = this.shape && partAt(this.shape, onView(view, at));
    if (!part || !pivot) return null;
    if (isRing(part)) {
      const held = holdRing(view, part, pivot, at, (point) => onView(view, point));
      const follow: Follow = (to) => {
        const turn = held?.turnTo(to, to.ctrlKey) ?? null;
        return turn === null ? null : { by: [0, 0], turn, about: part };
      };
      return held && new Pull(this.#kit, { part, pivot, from: held.from }, follow);
    }
    const follow = this.#follows(part, pivot, at);
    const copies = at.shiftKey && !isHandle(part);
    return follow && new Pull(this.#kit, { part, pivot, copies }, follow);
  }

  /** What a drag of an arrow, the square or a handle does, from where it is taken hold of; null where that cannot be told. */
  #follows(part: Exclude<GizmoPart, "up" | "east" | "north">, pivot: Pivot, at: Press) {
    const { view } = this.#kit;
    if (part === "size") {
      const start = onView(view, at);
      return (to: Press) => sizeOf(part, timesOf(start, onView(view, to)), to.ctrlKey);
    }
    if (part === "xy") {
      const from = gripOnLevel(view.ray(at), pivot);
      const follow: Follow = (to) => {
        const grip = gripOnLevel(view.ray(to), pivot);
        return from && grip && moveOf(from, grip, to.ctrlKey);
      };
      return from && follow;
    }
    const way = wayOf(part, this.#look?.mode === "scale" ? this.#look.axes : []);
    const from = gripAlong(way, view.ray(at), pivot);
    if (from === null) return null;
    const follow: Follow = (to) => {
      const grip = gripAlong(way, view.ray(to), pivot);
      if (grip === null) return null;
      if (part === "z") return riseOf(from, grip, to.ctrlKey);
      if (isHandle(part)) return sizeOf(part, grip / from, to.ctrlKey);
      const along = (far: number) => (part === "x" ? ([far, 0] as const) : ([0, far] as const));
      return moveOf(along(from), along(grip), to.ctrlKey);
    };
    return follow;
  }
}

/** What is held of the gizmo. */
type Grip = {
  part: GizmoPart;
  pivot: Pivot;
  /** The angle at which a ring is held, in radians. */
  from?: number;
  /** Whether copies of the things go with it, and they stay. */
  copies?: boolean;
};

/** The height halfway between the lowest and the highest of the middles of some things. */
function heightOf(view: Pick<MapView, "middleOf">, things: readonly PlacedThing[]): number {
  const heights = things.map((thing) => view.middleOf(thing)[2]);
  const least = heights.reduce((a, b) => Math.min(a, b), Infinity);
  return (least + heights.reduce((a, b) => Math.max(a, b), -Infinity)) / 2;
}

/**
 * A part of the gizmo follows the mouse, and the things chosen or copies of them with it. Where there is no room for them they
 * stay as they last had some.
 */
class Pull implements Drag {
  readonly part: GizmoPart;
  /** Where the gizmo's middle was when it was taken hold of. */
  readonly pivot: Pivot;
  #change = $state.raw<Change>({ by: [0, 0], turn: 0 });
  readonly #kit: Kit;
  readonly #follow: Follow;
  readonly #from: number;
  readonly #copies: boolean;

  constructor(kit: Kit, { part, pivot, from = 0, copies = false }: Grip, follow: Follow) {
    this.#kit = kit;
    this.part = part;
    this.pivot = pivot;
    this.#follow = follow;
    this.#from = from;
    this.#copies = copies;
  }

  move(to: Press): void {
    const follows = this.#follow(to);
    const change = follows && { ...follows, copies: this.#copies };
    if (change && fits(this.#kit, change)) this.#change = change;
  }

  /** How much larger the things are by now; null while no handle is held. */
  get size(): Sizing | null {
    return isHandle(this.part) ? (this.#change.size ?? [1, 1, 1]) : null;
  }

  /** The ring that is held, and how far it has turned; null while it is another part. */
  get turning(): Turning | null {
    if (!isRing(this.part)) return null;
    return { ring: this.part, from: this.#from, to: this.#from + this.#change.turn };
  }

  get ghosts(): PlacedThing[] {
    return ghostsOf(this.#kit, this.#change);
  }

  get middle(): Point {
    return middleAfter(this.#kit, this.#change);
  }

  end(): Promise<void> {
    return make(this.#kit, this.#change);
  }
}
