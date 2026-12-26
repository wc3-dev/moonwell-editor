import type { PlacedThing } from "../../bridge/index.ts";
import type { At, MapView, Outline, RegionShape } from "../../mapView/index.ts";
import type { Box } from "../choosing.ts";

/** A point of the ground. */
export type Point = readonly [x: number, y: number];

/** Where the mouse is, and which keys are held with it. */
export type Press = At & {
  /** The ground there; null off the map. */
  ground: Point | null;
  shiftKey: boolean;
  ctrlKey: boolean;
};

/** What shows over the map while a tool is in hand, or something is dragged. */
type Showing = {
  /** Things as they would stand on the map. */
  readonly ghosts?: readonly PlacedThing[];
  readonly outlines?: readonly Outline[];
  /** Regions as they would be, each in place of the one on the map with its number. */
  readonly regions?: readonly RegionShape[];
  /** A box over the view. */
  readonly box?: Box | null;
  /** The mouse's pointer, as CSS names it; the usual one without. */
  readonly cursor?: string;
};

/** What the left button does on the map with a tool in hand. */
export type Hand = Showing & {
  /** The button goes down. Gives what follows the mouse from then on, if anything does. */
  press(at: Press): Drag | null;
};

/** What follows the mouse while the button is down. */
export type Drag = Showing & {
  /** Where the middle of the things chosen is by now, with which their gizmo goes; null while they stay. */
  readonly middle?: Point | null;
  move(to: Press): void;
  /** The button is let go. If this gives a promise, the ghosts, regions and the gizmo stay where they are until it has ended. */
  end(at: Press): unknown;
  /** It stops where it is, and nothing comes of it: the user pressed Esc, or the browser took the mouse away. */
  drop?(): void;
};

/** How many pixels the mouse goes before a press is a drag. */
export const leastDrag = 4;

/** Whether the mouse has gone far enough from where it was pressed for a drag. */
export const isDragged = (from: At, to: At): boolean =>
  Math.hypot(to.clientX - from.clientX, to.clientY - from.clientY) >= leastDrag;

/** The most ghosts there are at once. */
export const mostGhosts = 500;

/** A point of the page in the view's pixels, from its top left. */
export function onView({ canvas }: Pick<MapView, "canvas">, { clientX, clientY }: At) {
  const { left, top } = canvas.getBoundingClientRect();
  return [clientX - left, clientY - top] satisfies [number, number];
}
