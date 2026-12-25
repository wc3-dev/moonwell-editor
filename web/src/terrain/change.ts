import { type PlacedThing, part } from "../bridge/index.ts";
import { mostGhosts, type Point } from "./hands/hand.ts";
import type { Kit } from "./kit.ts";

const messages = part("terrain");

/** What is done to the things chosen, to all alike: how far they move, and how far they turn about their middle, in radians. */
export type Change = {
  by: Point;
  turn: number;
  /** The steps that `by` is in, if it is in any, so that what stands on the grid keeps its place among the rest. */
  step?: number;
};

/** The rectangle around some points of the map. */
export function around(points: readonly { x: number; y: number }[]) {
  const most = (values: number[]) => values.reduce((a, b) => Math.max(a, b), -Infinity);
  const least = (values: number[]) => values.reduce((a, b) => Math.min(a, b), Infinity);
  const [xs, ys] = [points.map(({ x }) => x), points.map(({ y }) => y)];
  return { left: least(xs), bottom: least(ys), right: most(xs), top: most(ys) };
}

/** Where things turn about together, as the core has it. */
export function middleOf(things: readonly PlacedThing[]): Point {
  const { left, bottom, right, top } = around(things);
  return [(left + right) / 2, (bottom + top) / 2];
}

/** Where each of some things is once they have turned about their middle. */
function turned(things: readonly PlacedThing[], turn: number) {
  const [middleX, middleY] = middleOf(things);
  const [sin, cos] = [Math.sin(turn), Math.cos(turn)];
  return (thing: PlacedThing) => {
    const [right, ahead] = [thing.x - middleX, thing.y - middleY];
    return { x: middleX + right * cos - ahead * sin, y: middleY + right * sin + ahead * cos };
  };
}

/**
 * A change that keeps the things chosen on the map, as the core has it. They go as far as the outermost of them can, all alike,
 * so that they keep their places to each other; what is off the map already goes no further off it.
 */
function kept({ chosen, view }: Pick<Kit, "chosen" | "view">, change: Change): Change {
  const { by, turn, step } = change;
  const { edges } = view;
  if (!edges || chosen.things.length === 0) return change;
  const now = around(chosen.things);
  const then = turn === 0 ? now : around(chosen.things.map(turned(chosen.things, turn)));
  const within = (far: number, least: number, most: number) => {
    const may = Math.max(least, Math.min(most, far));
    return step ? Math.trunc(may / step) * step : may;
  };
  const [left, right] = [Math.min(edges.left, now.left), Math.max(edges.right, now.right)];
  const [bottom, top] = [Math.min(edges.bottom, now.bottom), Math.max(edges.top, now.top)];
  return {
    by: [
      within(by[0], left - then.left, right - then.right),
      within(by[1], bottom - then.bottom, top - then.top),
    ],
    turn,
  };
}

/** Where the middle of the things chosen is after a change. */
export function middleAfter(kit: Pick<Kit, "chosen" | "view">, change: Change): Point {
  const [x, y] = middleOf(kit.chosen.things);
  const { by } = kept(kit, change);
  return [x + by[0], y + by[1]];
}

const isNone = ({ by, turn }: Change): boolean => by[0] === 0 && by[1] === 0 && turn === 0;

/** The things chosen as a change would have them, each as high over the ground as now; the first of them when they are many. */
export function ghostsOf(kit: Pick<Kit, "chosen" | "view">, change: Change): PlacedThing[] {
  const { chosen, view } = kit;
  const { by, turn } = kept(kit, change);
  if (isNone({ by, turn })) return [];
  const place = turned(chosen.things, turn);
  return chosen.things.slice(0, mostGhosts).map((thing) => {
    const at = place(thing);
    const [x, y] = [at.x + by[0], at.y + by[1]];
    const over = thing.z - view.groundAt(thing.x, thing.y);
    return { ...thing, x, y, z: view.groundAt(x, y) + over, facing: thing.facing + turn };
  });
}

/** Changes the things chosen, as one edit. Ends once the view has it. */
export async function make(kit: Pick<Kit, "chosen" | "edit" | "view">, change: Change) {
  const { chosen, edit } = kit;
  const { numbers } = chosen;
  const { by, turn } = kept(kit, change);
  if (numbers.length === 0 || isNone({ by, turn })) return;
  if (turn !== 0) {
    const [degrees, together] = [(turn * 180) / Math.PI, numbers.length > 1];
    await edit(() => messages.turn({ numbers, degrees, together }));
  } else {
    const things = chosen.things.map(({ number, x, y }) => ({
      number,
      x: x + by[0],
      y: y + by[1],
    }));
    await edit(() => messages.move({ things }));
  }
}
