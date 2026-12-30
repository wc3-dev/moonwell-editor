/**
 * Where there is room on the map: which things take some, and which of them another would stand in, as the core has it
 * (Crowding.cs), and where the water is too deep for a thing (DeepWater.cs), so that what is dragged or placed shows it before the
 * core is asked.
 */
import { type Body, type PlacedThing, pathingRules } from "../bridge/index.ts";
import { type Land, quartersOf } from "./limits.ts";

const { cellSize } = pathingRules;

/** What counts of a thing. */
export type Standing = Pick<PlacedThing, "kind" | "x" | "y" | "facing" | "body">;

/** The side of the squares things are kept in, so that only those near one are looked at. */
const square = 512;

/**
 * Units that stand right beside each other come this near by the digits of their places alone, as when they are turned together.
 */
const touching = 0.05;

/** How far a body reaches from where it stands. */
const reachOf = ({ radius, across, up }: Body) =>
  Math.max(radius, (Math.max(across, up) * cellSize) / 2);

/** How a body's texture lies on the map's cells: from which, how many, and what is on one of them. */
type Lie = {
  left: number;
  bottom: number;
  right: number;
  top: number;
  cellAt(x: number, y: number): string;
};

/** Things that others may stand in, by their numbers. */
export type Under = ReadonlySet<number>;

export class Room {
  readonly #squares = new Map<string, PlacedThing[]>();
  #furthest = 0;

  constructor(things: Iterable<PlacedThing> = []) {
    for (const thing of things) this.add(thing);
  }

  /** Counts one more thing. */
  add(thing: PlacedThing): void {
    if (!thing.body) return;
    this.#furthest = Math.max(this.#furthest, reachOf(thing.body));
    const key = keyOf(squareOf(thing.x), squareOf(thing.y));
    const there = this.#squares.get(key);
    if (there) there.push(thing);
    else this.#squares.set(key, [thing]);
  }

  /** The things that one stands in, but for those with the numbers `besides`. */
  *under(thing: Standing, besides?: Under): Generator<PlacedThing> {
    if (!thing.body) return;
    const { x, y } = thing;
    const reach = reachOf(thing.body) + this.#furthest;
    for (let row = squareOf(y - reach); row <= squareOf(y + reach); row++) {
      for (let column = squareOf(x - reach); column <= squareOf(x + reach); column++) {
        for (const other of this.#squares.get(keyOf(column, row)) ?? []) {
          if (!besides?.has(other.number) && meet(thing, other)) yield other;
        }
      }
    }
  }

  /** Whether a thing can stand where it is. */
  has(thing: Standing): boolean {
    return this.under(thing).next().done === true;
  }

  /**
   * Whether things can go from where they are to where they would be: they come to stand in none that they did not stand in
   * before, be it another one of them, nor in themselves, as a copy of one would.
   * @param now Some things as they are, and `after` the same, or copies of them, as they would be.
   * @param going The numbers of all that go along with them, which do not count where they are now.
   */
  lets(now: readonly PlacedThing[], after: readonly PlacedThing[], going: Under): boolean {
    const alone = after.every((thing, at) => {
      const others = [...this.under(thing, going)];
      const was = now[at];
      if (others.length === 0 || !was) return others.length === 0;
      const before = new Set(this.under(was, going));
      before.delete(was);
      return others.every((other) => before.has(other));
    });
    // Those that all go equally far stand to each other as before.
    if (!alone || goAlike(now, after)) return alone;
    const before = pairsOf(now);
    return [...pairsOf(after)].every((pair) => before.has(pair));
  }
}

/** Whether things all go equally far, without a turn. */
function goAlike(now: readonly PlacedThing[], after: readonly PlacedThing[]): boolean {
  const [was, is] = [now[0], after[0]];
  if (!was || !is) return true;
  const [farX, farY] = [is.x - was.x, is.y - was.y];
  return after.every((thing, at) => {
    const before = now[at];
    return (
      before?.facing === thing.facing &&
      Math.abs(thing.x - before.x - farX) < touching / 10 &&
      Math.abs(thing.y - before.y - farY) < touching / 10
    );
  });
}

/** Which of some things stand in each other, by their numbers. */
function pairsOf(things: readonly PlacedThing[]): Set<string> {
  const room = new Room(things);
  return new Set(
    things.flatMap((thing) =>
      [...room.under(thing)]
        .filter(({ number }) => number > thing.number)
        .map(({ number }) => `${thing.number} ${number}`),
    ),
  );
}

const squareOf = (at: number) => Math.floor(at / square);
const keyOf = (column: number, row: number) => `${column},${row}`;

function meet(one: Standing, other: Standing): boolean {
  const [body, otherBody] = [one.body, other.body];
  if (!body || !otherBody) return false;
  if (body.across > 0) {
    return otherBody.across > 0
      ? texturesMeet(lieOf(one, body), lieOf(other, otherBody))
      : circleMeets(other, otherBody, lieOf(one, body));
  }
  if (otherBody.across > 0) return circleMeets(one, body, lieOf(other, otherBody));
  const apart = Math.hypot(one.x - other.x, one.y - other.y);
  return body.air === otherBody.air && apart < body.radius + otherBody.radius - touching;
}

/**
 * It turns by quarters, with its middle where the thing stands (PictureLie.cs), but a building's lies one way however that faces. The
 * map's cells begin at a multiple of theirs.
 */
function lieOf({ kind, x, y, facing }: Standing, body: Body): Lie {
  const turns = kind === "unit" ? 0 : (quartersOf(facing) + 1) % 4;
  const [across, up] = turns % 2 === 0 ? [body.across, body.up] : [body.up, body.across];
  const left = Math.round(x / cellSize - across / 2);
  const bottom = Math.round(y / cellSize - up / 2);
  const cellAt = (cellX: number, cellY: number) => {
    const [column, row] = [cellX - left, cellY - bottom];
    const [pixelX, pixelY] = (
      [
        [column, row],
        [row, across - 1 - column],
        [across - 1 - column, up - 1 - row],
        [up - 1 - row, column],
      ] as const
    )[turns] ?? [column, row];
    return body.cells[pixelY * body.across + pixelX] ?? "0";
  };
  return { left, bottom, right: left + across, top: bottom + up, cellAt };
}

function texturesMeet(one: Lie, other: Lie): boolean {
  const right = Math.min(one.right, other.right);
  const top = Math.min(one.top, other.top);
  for (let y = Math.max(one.bottom, other.bottom); y < top; y++) {
    for (let x = Math.max(one.left, other.left); x < right; x++) {
      if (one.cellAt(x, y) !== "0" && other.cellAt(x, y) !== "0") return true;
    }
  }
  return false;
}

/** Whether a unit's circle has a cell in it where nothing walks. */
function circleMeets({ x, y }: Standing, { air, radius }: Body, lie: Lie): boolean {
  if (air) return false;
  const first = (at: number, least: number) =>
    Math.max(least, Math.floor((at - radius) / cellSize));
  /** How far a point is from the cell with a number, along one way. */
  const from = (at: number, cell: number) =>
    at - Math.min(Math.max(at, cell * cellSize), (cell + 1) * cellSize);
  for (let row = first(y, lie.bottom); row < lie.top && row * cellSize < y + radius; row++) {
    for (let cell = first(x, lie.left); cell < lie.right && cell * cellSize < x + radius; cell++) {
      const apart = Math.hypot(from(x, cell), from(y, row));
      if (lie.cellAt(cell, row) === "2" && apart < radius - touching) return true;
    }
  }
  return false;
}

/** What says where only ships go. */
type Water = Pick<Land, "onlyShipsAt">;

/** All of the map's cells, those that nothing walks on where only ships go. */
const deepOf = (water: Water): Lie => ({
  left: -Infinity,
  bottom: -Infinity,
  right: Infinity,
  top: Infinity,
  cellAt: (x, y) => (water.onlyShipsAt((x + 0.5) * cellSize, (y + 0.5) * cellSize) ? "2" : "0"),
});

/** Whether a thing walks and has deep water where it stands. That may not be known yet (`MapView.setPathing`): then the core says it. */
export function isTooDeep(water: Water, thing: PlacedThing): boolean {
  const { body, limits, x, y } = thing;
  if (!limits?.walks) return false;
  return water.onlyShipsAt(x, y) || (body !== null && circleMeets(thing, body, deepOf(water)));
}

/** What tints a thing that cannot stand where it would. */
const refused = 0xff3030;

/**
 * Things as they would stand on the map, those red that cannot stand there.
 * @param room The room there is; null where they may stand in others.
 * @param water Where the water is deep; null where it is about to be other water.
 */
export const marked = (
  ghosts: readonly PlacedThing[],
  room: Room | null,
  water: Water | null,
): PlacedThing[] =>
  ghosts.map((ghost) =>
    room?.has(ghost) === false || (water && isTooDeep(water, ghost))
      ? { ...ghost, tint: refused }
      : ghost,
  );
