/**
 * Where there is room on the map: which things take some, and which of them another would stand in, as the core has it
 * (Crowding.cs), and where the ground is barred to a thing (BarredGround.cs), so that what is dragged or placed shows it before the
 * core is asked.
 */
import { type Body, type PlacedThing, pathingRules } from "../bridge/index.ts";
import { type Land, quartersOf } from "./limits.ts";

const { blighted, cellSize, cliff, notFlyable, notFloatable, notSwimmable, water } = pathingRules;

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

/** The bits of a texture's digit where nothing walks, and where nothing flies (Body.cs). */
const [noWalking, noFlying] = [2, 4];

/** A cell of the map's pathing, counted from 0, 0. */
type Cell = readonly [column: number, row: number];

/** Some of those cells, from the left and bottom ones up to the right and top ones, which are none of them any more. */
type Cells = { left: number; bottom: number; right: number; top: number };

/** How a body's texture lies on them, and what digit is on one of them. */
type Lie = Cells & { cellAt(x: number, y: number): string };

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
    for (const other of this.#near(thing.x, thing.y, reachOf(thing.body))) {
      if (!besides?.has(other.number) && meet(thing, other)) yield other;
    }
  }

  /** Whether a doodad's texture covers a cell of the map's pathing. */
  hasDoodadOn([column, row]: Cell): boolean {
    for (const thing of this.#near((column + 0.5) * cellSize, (row + 0.5) * cellSize, cellSize)) {
      if (thing.kind !== "doodad" || !thing.body) continue;
      const lie = lieOf(thing, thing.body);
      const within = column >= lie.left && column < lie.right && row >= lie.bottom && row < lie.top;
      if (within && lie.cellAt(column, row) !== "0") return true;
    }
    return false;
  }

  /** Those near enough to a place to meet a body there that reaches so far. */
  *#near(x: number, y: number, far: number): Generator<PlacedThing> {
    const reach = far + this.#furthest;
    for (let row = squareOf(y - reach); row <= squareOf(y + reach); row++) {
      for (let column = squareOf(x - reach); column <= squareOf(x + reach); column++) {
        yield* this.#squares.get(keyOf(column, row)) ?? [];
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
      : meetsTexture(other, one.kind, lieOf(one, body));
  }
  if (otherBody.across > 0) return meetsTexture(one, other.kind, lieOf(other, otherBody));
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

/** The cells that the square around a thing's circle covers, which count where the circle comes near them slantwise too (CellsUnder.cs). */
function squareAround({ x, y, body }: Standing): Cells {
  const reach = Math.max((body?.radius ?? 0) - touching, 0);
  const at = (place: number) => Math.floor(place / cellSize);
  return {
    left: at(x - reach),
    bottom: at(y - reach),
    right: at(x + reach) + 1,
    top: at(y + reach) + 1,
  };
}

/** Whether a unit or an item meets the texture of a thing of a kind: one that flies only a doodad's, where nothing flies. */
function meetsTexture(unit: Standing, kind: PlacedThing["kind"], lie: Lie): boolean {
  const air = unit.body?.air ?? false;
  if (air && kind !== "doodad") return false;
  const around = squareAround(unit);
  for (let y = Math.max(around.bottom, lie.bottom); y < Math.min(around.top, lie.top); y++) {
    for (let x = Math.max(around.left, lie.left); x < Math.min(around.right, lie.right); x++) {
      if ((Number(lie.cellAt(x, y)) & (air ? noFlying : noWalking)) !== 0) return true;
    }
  }
  return false;
}

/** The cells that a thing covers: those of its texture, or of the square around it, or the one that it stands in. */
function* cellsUnder(thing: Standing): Generator<Cell> {
  const lie = thing.body && thing.body.across > 0 ? lieOf(thing, thing.body) : null;
  const { left, bottom, right, top } = lie ?? squareAround(thing);
  for (let y = bottom; y < top; y++) {
    for (let x = left; x < right; x++) if (lie?.cellAt(x, y) !== "0") yield [x, y];
  }
}

/** A cell's own bits, and whether it is a cliff or water (BarredGround.cs). A bridge's has none of its own, or only blight. */
function bitsOf(cell: number): number {
  const isCliff = (cell & (notSwimmable | notFlyable)) === notSwimmable;
  const isWater = (cell & ~blighted) !== 0 && (cell & notFloatable) === 0;
  return cell | (isCliff ? cliff : 0) | (isWater ? water : 0);
}

/** The ground, and what stands on it. */
type Site = { room: Room; view: Pick<Land, "pathingAt"> };

/**
 * Whether the ground is barred to a thing where it stands. What the doodads there make of the pathing does not count, as they take up
 * room themselves. The pathing may not be there yet (`MapView.setPathing`): then the core says it.
 */
export function isBarred({ room, view }: Site, thing: PlacedThing): boolean {
  const bars = thing.limits?.bars ?? 0;
  if (bars === 0) return false;
  for (const at of cellsUnder(thing)) {
    const [column, row] = at;
    const cell = view.pathingAt((column + 0.5) * cellSize, (row + 0.5) * cellSize) ?? 0;
    if ((bitsOf(cell) & bars) !== 0 && !room.hasDoodadOn(at)) return true;
  }
  return false;
}

/** What tints a thing that cannot stand where it would. */
const refused = 0xff3030;

/** Things as they would stand on the map, those red that cannot stand there. */
export const marked = (
  ghosts: readonly PlacedThing[],
  stands: (ghost: PlacedThing) => boolean,
): PlacedThing[] => ghosts.map((ghost) => (stands(ghost) ? ghost : { ...ghost, tint: refused }));
