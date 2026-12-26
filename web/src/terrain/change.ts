import { mat4 } from "gl-matrix";
import { type PlacedThing, part, type TurnAxis } from "../bridge/index.ts";
import { mostGhosts, type Point } from "./hands/hand.ts";
import type { Kit } from "./kit.ts";
import { snapped } from "./placing.ts";

const messages = part("terrain");

/**
 * What is done to the things chosen, to all alike: how far they move, and how far they turn about their middle, in radians; or
 * how far the doodads and destructables among them tilt, each where it stands.
 */
export type Change = {
  by: Point;
  turn: number;
  /** The axis they turn about: up without it, else they tilt. */
  about?: TurnAxis;
  /** The steps that `by` is in, if it is in any, so that what stands on the grid keeps its place among the rest. */
  step?: number;
  /** Whether they may come to stand in others. */
  overlap?: boolean;
};

const degrees = (radians: number) => (radians * 180) / Math.PI;
const tilts = ({ about = "up" }: Change) => about !== "up";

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
  const { by, step } = change;
  const turn = tilts(change) ? 0 : change.turn;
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
    ...change,
    by: [
      within(by[0], left - then.left, right - then.right),
      within(by[1], bottom - then.bottom, top - then.top),
    ],
  };
}

/** Where the middle of the things chosen is after a change. */
export function middleAfter(kit: Pick<Kit, "chosen" | "view">, change: Change): Point {
  const [x, y] = middleOf(kit.chosen.things);
  const { by } = kept(kit, change);
  return [x + by[0], y + by[1]];
}

const isNone = ({ by, turn }: Change): boolean => by[0] === 0 && by[1] === 0 && turn === 0;

/** A thing turned about an axis of the map where it stands, as the core has it (Tilts.cs). */
export function tilted(thing: PlacedThing, about: TurnAxis, by: number): PlacedThing {
  const turn = about === "east" ? mat4.fromXRotation : mat4.fromYRotation;
  const matrix = turn(mat4.create(), by);
  mat4.rotateZ(matrix, matrix, thing.facing);
  mat4.rotateY(matrix, matrix, thing.pitch);
  mat4.rotateX(matrix, matrix, thing.roll);
  // Where its own axes point now.
  const [aheadX = 1, aheadY = 0, aheadZ = 0, , asideX = 0, asideY = 1, asideZ = 0, , , , over = 1] =
    matrix;
  const level = Math.hypot(aheadX, aheadY);
  const pitch = Math.atan2(-aheadZ, level);
  // Straight up or down, all of its turn is its facing.
  const straight = level < 1e-4;
  const facing = straight ? Math.atan2(-asideX, asideY) : Math.atan2(aheadY, aheadX);
  const roll = straight ? 0 : Math.atan2(asideZ, over);
  // One whose type has a facing of its own keeps it.
  return { ...thing, pitch, roll, facing: thing.fileFacing === null ? facing : thing.facing };
}

const isDoodad = ({ kind }: PlacedThing) => kind === "doodad" || kind === "destructable";

/** Some of the things chosen as they are, the first when they are many, and as a change would have them. */
function both(
  kit: Pick<Kit, "chosen" | "view">,
  change: Change,
): Record<"now" | "after", PlacedThing[]> {
  const { chosen, view } = kit;
  const { by, turn, about } = kept(kit, change);
  if (isNone({ by, turn })) return { now: [], after: [] };
  if (about && tilts(change)) {
    const now = chosen.things.filter(isDoodad).slice(0, mostGhosts);
    return { now, after: now.map((thing) => tilted(thing, about, turn)) };
  }
  const place = turned(chosen.things, turn);
  const now = chosen.things.slice(0, mostGhosts);
  const after = now.map((thing) => {
    const at = place(thing);
    const facing = thing.facing + turn;
    const { across = 0, up = 0 } = thing.body ?? {};
    const [x, y] = snapped([at.x + by[0], at.y + by[1]], [across, up], degrees(facing));
    const over = thing.z - view.groundAt(thing.x, thing.y);
    return { ...thing, x, y, z: view.groundAt(x, y) + over, facing };
  });
  return { now, after };
}

/** The things chosen as a change would have them, each as high over the ground as now; the first of them when they are many. */
export const ghostsOf = (kit: Pick<Kit, "chosen" | "view">, change: Change): PlacedThing[] =>
  both(kit, change).after;

/** Whether the things chosen can be changed so: there is room for them, or they may stand in others. */
export function fits(kit: Pick<Kit, "chosen" | "room" | "view">, change: Change): boolean {
  if (change.overlap) return true;
  const { now, after } = both(kit, change);
  return kit.room.lets(now, after, new Set(kit.chosen.numbers));
}

/** Changes the things chosen, as one edit. Ends once the view has it. */
export async function make(kit: Pick<Kit, "chosen" | "edit" | "view">, change: Change) {
  const { chosen, edit } = kit;
  const { by, turn, about } = kept(kit, change);
  const tilt = tilts(change);
  const numbers = tilt ? chosen.doodads : chosen.numbers;
  if (numbers.length === 0 || isNone({ by, turn })) return;
  const overlap = change.overlap ? { overlap: true } : {};
  if (tilt) {
    await edit(() =>
      messages.turn({ numbers, degrees: degrees(turn), together: false, about, ...overlap }),
    );
  } else if (turn !== 0) {
    const together = numbers.length > 1;
    await edit(() => messages.turn({ numbers, degrees: degrees(turn), together, ...overlap }));
  } else {
    const things = chosen.things.map(({ number, x, y }) => ({
      number,
      x: x + by[0],
      y: y + by[1],
    }));
    await edit(() => messages.move({ things, ...overlap }));
  }
}
