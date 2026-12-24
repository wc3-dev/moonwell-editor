import { type PlacedThing, part } from "../bridge/index.ts";
import { mostGhosts, type Point } from "./hands/hand.ts";
import type { Kit } from "./kit.ts";

const messages = part("terrain");

/** What is done to the things chosen, to all alike: how far they move, and how far they turn about their middle, in radians. */
export type Change = { by: Point; turn: number };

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

/** Where the middle of the things chosen is after a change. */
export function middleAfter({ chosen }: Pick<Kit, "chosen">, { by }: Change): Point {
  const [x, y] = middleOf(chosen.things);
  return [x + by[0], y + by[1]];
}

const isNone = ({ by, turn }: Change): boolean => by[0] === 0 && by[1] === 0 && turn === 0;

/** The things chosen as a change would have them, each as high over the ground as now; the first of them when they are many. */
export function ghostsOf({ chosen, view }: Pick<Kit, "chosen" | "view">, change: Change) {
  if (isNone(change)) return [];
  const { by, turn } = change;
  const [middleX, middleY] = middleOf(chosen.things);
  const [sin, cos] = [Math.sin(turn), Math.cos(turn)];
  return chosen.things.slice(0, mostGhosts).map((thing): PlacedThing => {
    const [right, ahead] = [thing.x - middleX, thing.y - middleY];
    const x = middleX + right * cos - ahead * sin + by[0];
    const y = middleY + right * sin + ahead * cos + by[1];
    const over = thing.z - view.groundAt(thing.x, thing.y);
    return { ...thing, x, y, z: view.groundAt(x, y) + over, facing: thing.facing + turn };
  });
}

/** Changes the things chosen, as one edit. Ends once the view has it. */
export async function make({ chosen, edit }: Pick<Kit, "chosen" | "edit">, change: Change) {
  const { numbers } = chosen;
  if (numbers.length === 0 || isNone(change)) return;
  const { by, turn } = change;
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
