import { mat4 } from "gl-matrix";
import {
  type MapRect,
  type PlacedThing,
  part,
  type TurnAxis,
  thingRules,
} from "../bridge/index.ts";
import type { Held, Some } from "./chosen.svelte.ts";
import { mostGhosts, type Point } from "./hands/hand.ts";
import type { Kit } from "./kit.ts";
import {
  type Cells,
  cellsOf,
  faced,
  isDoodad,
  keepsToGrid,
  overOf,
  resized,
  snapped,
  stoodAt,
} from "./limits.ts";
import { isTooDeep } from "./room.ts";

const messages = part("terrain");
const { grid } = thingRules;

/** What the scale of a thing along each of its own axes is multiplied by. */
export type Sizing = readonly [x: number, y: number, z: number];

/**
 * What is done to the things chosen, to all alike: how far they move, and how far they turn about their middle, in radians; or
 * how far the doodads and destructables among them tilt, rise or grow, each where it stands.
 */
export type Change = {
  by: Point;
  turn: number;
  /** How far up they go; down below 0. */
  rise?: number;
  size?: Sizing;
  /** The axis they turn about: up without it, else they tilt. */
  about?: TurnAxis;
  /**
   * The steps that `by` is in. Without it they go by those of the grid when one of them keeps to that, so that all keep their
   * places to each other.
   */
  step?: number;
  /** Whether copies of them do so, and they stay as they are. */
  copies?: boolean;
};

/** The things that a change is of, and the map that they stand on. */
type Ground = Pick<Kit, "coming" | "view">;
/** What makes a change. */
type Makes = Pick<Kit, "drawn" | "edit" | "send" | "tools" | "view">;

const degrees = (radians: number) => (radians * 180) / Math.PI;
const tilts = ({ about = "up" }: Change) => about !== "up";

/** The rectangle around some points of the map. */
export function around(points: readonly { x: number; y: number }[]) {
  const most = (values: number[]) => values.reduce((a, b) => Math.max(a, b), -Infinity);
  const least = (values: number[]) => values.reduce((a, b) => Math.min(a, b), Infinity);
  const [xs, ys] = [points.map(({ x }) => x), points.map(({ y }) => y)];
  return { left: least(xs), bottom: least(ys), right: most(xs), top: most(ys) };
}

/**
 * Whether the texture of a thing lies as before after a quarter turn, though it is not as high as it is wide: that of a building, and
 * of what has a facing of its own.
 */
function staysLying(thing: PlacedThing): boolean {
  const [across, up] = cellsOf(thing);
  return across !== up && (!isDoodad(thing) || thing.limits?.turns === "never");
}

/**
 * How far up from its middle the point is that such a thing goes round with in a quarter turn, as the core has it
 * (`ThingEdits.BelowOf`): half a square below it when its own middle would come to lie between two places of the grid.
 */
function belowOf(thing: PlacedThing): number {
  const [across, up] = squares(cellsOf(thing));
  return staysLying(thing) && (across - up) % 2 !== 0 ? -grid / 2 : 0;
}

/**
 * The box that things turn about the middle of, as the core has it (`ThingEdits.SquaresOf`): around all the squares of the grid that
 * they cover, or that they are in. When none of them keeps to the grid it is the one around where they are.
 * @param forQuarter Whether it is for a quarter turn: it has as many squares up as across of what stays lying then.
 */
function boxOf(things: readonly PlacedThing[], forQuarter = false) {
  if (!things.some(keepsToGrid)) return around(things);
  // A place on a line of the grid can lie just beside it by the digits that it has.
  const lines = (at: number, half: number) => Math.round(((at + half) / grid) * 1000) / 1000;
  const corners = things.flatMap((thing) => {
    const lies = forQuarter && staysLying(thing);
    const [x, y] = [thing.x, thing.y + (lies ? belowOf(thing) : 0)];
    const [across, up] = squares(cellsOf(thing));
    const [halfX, halfY] = [(across * grid) / 2, ((lies ? across : up) * grid) / 2];
    return [
      { x: Math.floor(lines(x, -halfX)) * grid, y: Math.floor(lines(y, -halfY)) * grid },
      { x: Math.ceil(lines(x, halfX)) * grid, y: Math.ceil(lines(y, halfY)) * grid },
    ];
  });
  return around(corners);
}

/** How many squares of the grid a pathing texture has each way. */
const squares = ([across, up]: Cells): Cells => [Math.floor(across / 2), Math.floor(up / 2)];

/** Where things turn about together, as the core has it: for a quarter turn, or for any other. */
export function middleOf(things: readonly PlacedThing[], forQuarter = false): Point {
  const { left, bottom, right, top } = boxOf(things, forQuarter);
  return [(left + right) / 2, (bottom + top) / 2];
}

/** A turn that differs from a quarter by less than this, in radians, is one, as in the core (ThingTurn.cs). */
const exact = (0.01 * Math.PI) / 180;

/** The sine and the cosine of a turn, which are whole for a quarter and a half turn. */
function sinCos(turn: number): [sin: number, cos: number] {
  const [sin, cos] = [Math.sin(turn), Math.cos(turn)];
  if (Math.abs(cos) < exact) return [Math.sign(sin), 0];
  return Math.abs(sin) < exact ? [0, Math.sign(cos)] : [sin, cos];
}

const isQuarter = (turn: number): boolean => sinCos(turn)[1] === 0;

/**
 * How far to the right and up a box of so many squares goes in a quarter turn, as its middle would come to lie between two places of
 * the grid: up when it comes to stand upright, and down when it comes to lie (`ThingEdits.HalfStep`).
 */
function halfStep([across, up]: Cells): number {
  if ((across - up) % 2 === 0) return 0;
  return across > up ? grid / 2 : -grid / 2;
}

/** How far things go to the right and up once they have turned about their middle, or one where it stands. */
function stepOf(things: readonly PlacedThing[], turn: number): number {
  const [first] = things;
  if (first && things.length === 1) {
    const [before, after] = [cellsOf(first), cellsOf(tilted(first, "up", turn))];
    return before[0] === after[0] && before[1] === after[1] ? 0 : halfStep(squares(before));
  }
  if (!isQuarter(turn) || !things.some(keepsToGrid)) return 0;
  const { left, bottom, right, top } = boxOf(things, true);
  return halfStep([(right - left) / grid, (top - bottom) / grid]);
}

/** Where each of some things is once they have turned about their middle. */
function turned(things: readonly PlacedThing[], turn: number) {
  const quarter = isQuarter(turn);
  const [middleX, middleY] = middleOf(things, quarter);
  const [sin, cos] = sinCos(turn);
  const step = stepOf(things, turn);
  return (thing: PlacedThing) => {
    const below = quarter ? belowOf(thing) : 0;
    const [right, ahead] = [thing.x - middleX, thing.y + below - middleY];
    return {
      x: middleX + right * cos - ahead * sin + step,
      y: middleY + right * sin + ahead * cos - below + step,
    };
  };
}

/** Whether a thing is one that can be there twice: a player has one start location. */
export const isNoStart = ({ kind }: PlacedThing): boolean => kind !== "startLocation";

/** The things of a change that go, or whose copies do. */
const goingOf = ({ things }: Some, { copies }: Change) =>
  copies ? things.filter(isNoStart) : things;

/** Where things in a box can go: anywhere on the map, and off it no further than they are. */
const roomFor = (edges: MapRect, box: MapRect): MapRect => ({
  left: Math.min(edges.left, box.left),
  bottom: Math.min(edges.bottom, box.bottom),
  right: Math.max(edges.right, box.right),
  top: Math.max(edges.top, box.top),
});

/**
 * A change that keeps the things that go on the map, as the core has it. They go as far as the outermost of them can, all alike,
 * so that they keep their places to each other; what is off the map already goes no further off it.
 */
function kept({ coming, view }: Ground, change: Change): Change {
  const { by } = change;
  const turn = tilts(change) ? 0 : change.turn;
  const { edges } = view;
  const things = goingOf(coming, change);
  if (!edges || things.length === 0) return change;
  const step = change.step ?? (things.some(keepsToGrid) ? grid : 0);
  const now = around(things);
  const then = turn === 0 ? now : around(things.map(turned(things, turn)));
  const within = (far: number, least: number, most: number) => {
    if (step === 0) return Math.max(least, Math.min(most, far));
    const [low, high] = [Math.ceil(least / step), Math.floor(most / step)];
    return Math.max(low, Math.min(high, Math.floor(far / step + 0.5))) * step + 0;
  };
  const { left, bottom, right, top } = roomFor(edges, now);
  return {
    ...change,
    by: [
      within(by[0], left - then.left, right - then.right),
      within(by[1], bottom - then.bottom, top - then.top),
    ],
  };
}

/** Where the middle of the things chosen is after a change. */
export function middleAfter(kit: Ground, change: Change): Point {
  const { things } = kit.coming;
  const { by } = kept(kit, change);
  const { turn } = change;
  const turns = !tilts(change) && turn !== 0;
  if (turns && isQuarter(turn) && things.some(staysLying)) {
    // Their box is not as it was before, turned.
    const place = turned(things, turn);
    const after = things.map((thing) => ({ ...tilted(thing, "up", turn), ...place(thing) }));
    const [x, y] = middleOf(after);
    return [x + by[0], y + by[1]];
  }
  const [x, y] = middleOf(things);
  const step = turns ? stepOf(things, turn) : 0;
  return [x + by[0] + step, y + by[1] + step];
}

const isNone = ({ by, turn, rise = 0, size = [1, 1, 1] }: Change): boolean =>
  by[0] === 0 && by[1] === 0 && turn === 0 && rise === 0 && size.every((times) => times === 1);

/** Turns a matrix the way a thing stands. */
function standing(matrix: mat4, { facing, pitch, roll }: PlacedThing): mat4 {
  mat4.rotateZ(matrix, matrix, facing);
  mat4.rotateY(matrix, matrix, pitch);
  return mat4.rotateX(matrix, matrix, roll);
}

/** A way on the map, one long. */
export type Way = readonly [x: number, y: number, z: number];

/** Where a thing's own axes point on the map: ahead, to its left and over it. */
export function axesOf(thing: PlacedThing): readonly [Way, Way, Way] {
  const matrix = standing(mat4.create(), thing);
  const at = (from: number): Way => [
    matrix[from] ?? 0,
    matrix[from + 1] ?? 0,
    matrix[from + 2] ?? 0,
  ];
  return [at(0), at(4), at(8)];
}

/** Turns a matrix about an axis of the map. */
const turns = { up: mat4.fromZRotation, east: mat4.fromXRotation, north: mat4.fromYRotation };

/** A thing turned about an axis of the map where it stands, as the core has it (Tilts.cs). */
export function tilted(thing: PlacedThing, about: TurnAxis, by: number): PlacedThing {
  const matrix = standing(turns[about](mat4.create(), by), thing);
  // One whose type keeps it from facing a way has the one that was asked for in the file.
  const asked = (thing.fileFacing ?? thing.facing) + by;
  if (thing.limits && thing.limits.turns !== "freely") {
    const facing = about === "up" ? faced(thing, asked) : thing.facing;
    const leans = thing.pitch !== 0 || thing.roll !== 0 || about !== "up";
    const now = { ...thing, facing };
    return leans ? pointed(now, [matrix[8] ?? 0, matrix[9] ?? 0, matrix[10] ?? 1]) : now;
  }
  if (about === "up") return { ...thing, facing: asked };
  // Where its own axes point now.
  const [aheadX = 1, aheadY = 0, aheadZ = 0, , asideX = 0, asideY = 1, asideZ = 0, , , , over = 1] =
    matrix;
  const level = Math.hypot(aheadX, aheadY);
  const pitch = Math.atan2(-aheadZ, level);
  // Straight up or down, all of its turn is its facing.
  const straight = level < 1e-4;
  const facing = straight ? Math.atan2(-asideX, asideY) : Math.atan2(aheadY, aheadX);
  const roll = straight ? 0 : Math.atan2(asideZ, over);
  return { ...thing, pitch, roll, facing };
}

/** An angle from -π to π. */
const within = (angle: number) => angle - 2 * Math.PI * Math.round(angle / (2 * Math.PI));

/**
 * A thing whose top points some way while it faces as it does. Of the two leans that do so it has the one nearer to how it leant
 * (`Tilts.Point`).
 */
function pointed(thing: PlacedThing, [topX, topY, topZ]: Way): PlacedThing {
  const [, , [nowX, nowY, nowZ]] = axesOf(thing);
  if (Math.hypot(nowX - topX, nowY - topY, nowZ - topZ) < 1e-4) return thing;
  const [sin, cos] = [Math.sin(thing.facing), Math.cos(thing.facing)];
  const [ahead, aside] = [topX * cos + topY * sin, topY * cos - topX * sin];
  const roll = Math.asin(Math.max(-1, Math.min(-aside, 1)));
  const pitch = Math.hypot(ahead, topZ) < 1e-4 ? thing.pitch : Math.atan2(ahead, topZ);
  const one = { pitch, roll };
  const other = { pitch: within(pitch + Math.PI), roll: within(Math.PI - roll) };
  const from = (lean: typeof one) =>
    Math.abs(within(lean.pitch - thing.pitch)) + Math.abs(within(lean.roll - thing.roll));
  return { ...thing, ...(from(one) <= from(other) ? one : other) };
}

/** A thing of another size, within what its type and the core let a scale be. */
const grown = (thing: PlacedThing, [x, y, z]: Sizing): PlacedThing => ({
  ...thing,
  scaleX: resized(thing, thing.scaleX, x),
  scaleY: resized(thing, thing.scaleY, y),
  scaleZ: resized(thing, thing.scaleZ, z),
});

/**
 * Where a thing comes to stand that goes to a point, by its type and the way it faces then (`ThingEdits.Stood`): on the map, or no
 * further off it than it was.
 * @param was The thing before that.
 */
function stood(
  edges: MapRect | null,
  was: PlacedThing,
  now: PlacedThing,
  at: Point,
  down: boolean,
) {
  const cells = cellsOf(now);
  if (!edges) return snapped(at, cells, down);
  const { left, bottom, right, top } = roomFor(edges, around([was]));
  const within = (point: number, least: number, most: number) =>
    Math.max(least, Math.min(point, most));
  const [x, y] = snapped([within(at[0], left, right), within(at[1], bottom, top)], cells, down);
  // The place on the grid nearest to the edge can be just over it.
  const inside = (point: number, least: number, most: number) => {
    if (point > most) return point - grid;
    return point < least ? point + grid : point;
  };
  return [inside(x, left, right), inside(y, bottom, top)] as const;
}

/**
 * The things chosen as they are, and as a change would have them.
 * @param most How many of them at the most, the first ones.
 */
function both(kit: Ground, change: Change, most = Infinity) {
  const { coming, view } = kit;
  const to = kept(kit, change);
  if (isNone(to)) return { now: [], after: [] };
  const { by, turn, about, rise, size } = to;
  const going = goingOf(coming, change);
  if ((about && tilts(change)) || rise || size) {
    const now = going.filter(isDoodad).slice(0, most);
    const after = now.map((thing) => {
      if (size) return grown(thing, size);
      return rise ? { ...thing, z: thing.z + rise } : tilted(thing, about ?? "up", turn);
    });
    return { now, after };
  }
  const place = turned(going, turn);
  const down = stepOf(going, turn) > 0;
  const now = going.slice(0, most);
  const after = now.map((thing) => {
    const { x, y } = place(thing);
    const standing = turn === 0 ? thing : tilted(thing, "up", turn);
    const at = stood(view.edges, thing, standing, [x + by[0], y + by[1]], down);
    return stoodAt(view, standing, at, overOf(view, thing));
  });
  return { now, after };
}

/** The things chosen as a change would have them, each as high over what it stands on as now; the first of them when they are many. */
export const ghostsOf = (kit: Ground, change: Change): PlacedThing[] =>
  both(kit, change, mostGhosts).after;

/**
 * Whether the things chosen can be changed so: there is room for them, or they may stand in others, and none comes into water that is
 * too deep for it.
 */
export function fits(kit: Ground & Pick<Kit, "room" | "tools">, change: Change): boolean {
  // What only rises or grows covers the ground it did.
  if (change.rise || change.size) return true;
  const { now, after } = both(kit, change);
  const { tools, view } = kit;
  const sinks = after.some((thing, at) => {
    const was = now[at];
    return isTooDeep(view, thing) && !(was && isTooDeep(view, was));
  });
  if (sinks || tools.overlap) return !sinks;
  return kit.room.lets(now, after, new Set(change.copies ? [] : kit.coming.numbers));
}

/** Puts copies of the things held some way from them, which are chosen then. Gives how many. */
export async function duplicate(
  { drawn, send, tools }: Pick<Kit, "drawn" | "send" | "tools">,
  held: Held,
  [x, y, z]: readonly [number, number, number],
): Promise<number> {
  const numbers = held.now.things.filter(isNoStart).map(({ number }) => number);
  if (numbers.length === 0) return 0;
  const copies = await send(() => messages.duplicate({ numbers, x, y, z, ...tools.overlaps }));
  if (!copies) return 0;
  held.become(copies);
  await drawn.caughtUp();
  return copies.length;
}

/** Changes the things chosen, as one edit in its turn. Ends once the view has it. */
export const make = (kit: Makes & Pick<Kit, "inTurn">, change: Change): Promise<void> =>
  kit.inTurn((held) => makeNow(kit, held, change));

async function makeNow(kit: Makes, held: Held, change: Change): Promise<void> {
  const { edit, view } = kit;
  // They may stand elsewhere than when the change was asked for.
  const chosen = held.now;
  const to = kept({ coming: chosen, view }, change);
  const { by, turn, about, rise, size } = to;
  const tilt = tilts(change);
  const numbers = tilt || rise || size ? chosen.doodads : chosen.numbers;
  if (numbers.length === 0 || isNone(to)) return;
  const { overlaps } = kit.tools;
  if (change.copies) await duplicate(kit, held, [...by, rise ?? 0]);
  else if (size) {
    const [x, y, z] = size;
    await edit(() => messages.resize({ numbers, x, y, z }));
  } else if (rise) {
    await edit(() => messages.lift({ numbers, by: rise }));
  } else if (tilt) {
    await edit(() =>
      messages.turn({ numbers, degrees: degrees(turn), together: false, about, ...overlaps }),
    );
  } else if (turn !== 0) {
    const together = numbers.length > 1;
    await edit(() => messages.turn({ numbers, degrees: degrees(turn), together, ...overlaps }));
  } else {
    const things = chosen.things.map(({ number, x, y }) => ({
      number,
      x: x + by[0],
      y: y + by[1],
    }));
    await edit(() => messages.move({ things, ...overlaps }));
  }
}
