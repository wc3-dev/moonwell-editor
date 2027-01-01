import { type PlacedThing, type PlaceType, part } from "../../bridge/index.ts";
import type { Kit } from "../kit.ts";
import { isOn } from "../limits.ts";
import { crowded, ghostOf, type Spot, seeded, spotsUnder } from "../placing.ts";
import { isBarred, marked, Room } from "../room.ts";
import { type Drag, type Hand, type Held, mostGhosts, type Point, type Press } from "./hand.ts";
import { Queue } from "./queue.ts";
import type { ThingsHand } from "./things.svelte.ts";

const messages = part("terrain");

// The core takes what comes with one number for one drag, a page's that was loaded again too, so they start at the time.
let trails = Date.now();

/** Whether the things of a type all face one way, as some bridges do. */
const isFixed = (type: PlaceType | null) => (type?.fixedFacing ?? -1) >= 0;

/** A thing to place: where it goes, and how it looks there. */
type Planted = { spot: Spot; ghost: PlacedThing };

/** How far a notch of the wheel turns the next one, in degrees. */
const turn = 15;

/**
 * The Place tools: a click puts down the type chosen, which shows under the mouse before, red where it cannot stand. A click there
 * does nothing, also on a thing, which it does not choose (mdlsvensson, 2026-12-30). A drag puts down another as soon as there is
 * room beside the last, as World Editor's does (mdlsvensson, 2026-12-25). With Ctrl a click takes the type of what is under it.
 */
export class PlaceHand implements Hand {
  readonly #kit: Kit;
  readonly #things: ThingsHand;
  readonly #type: () => PlaceType | null;
  // What the next click leaves to chance. It is the same while the mouse moves.
  #seed = $state.raw(Math.floor(Math.random() * 2 ** 32));
  /** Where the mouse was when the last drag ended: nothing shows under it until it moves on. */
  #ended = $state.raw<Point | null>(null);

  /** @param type The type chosen; null while there is none. */
  constructor(kit: Kit, things: ThingsHand, type: () => PlaceType | null) {
    this.#kit = kit;
    this.#things = things;
    this.#type = type;
  }

  get #size(): number {
    const { placing, spread } = this.#kit.tools;
    return placing.kind === "doodad" || placing.kind === "destructable" ? spread.size : 1;
  }

  /** What a click at a point puts on the map, and how it looks there. */
  #under(type: PlaceType, at: Point): Planted[] {
    const { spread, standing } = this.#kit.tools;
    const { view } = this.#kit;
    const { edges } = view;
    const brush = { ...spread, size: this.#size };
    return spotsUnder(type, standing, at, brush, seeded(this.#seed)).flatMap((spot) => {
      if (edges && !isOn(edges, spot)) return [];
      const ghost = ghostOf(type, spot, view);
      return ghost ? [{ spot, ghost }] : [];
    });
  }

  get ghosts(): PlacedThing[] {
    const type = this.#type();
    const kit = this.#kit;
    const { room, tools } = kit;
    const { ground } = kit.mouse;
    if (!type || !ground || ground === this.#ended) return [];
    const ghosts = this.#under(type, ground).map(({ ghost }) => ghost);
    const stands = (ghost: PlacedThing) =>
      !isBarred(kit, ghost) && (tools.overlap || room.has(ghost));
    return marked(ghosts.slice(-mostGhosts), stands);
  }

  /** With Ctrl it turns the next one, and with Shift it makes the brush larger. */
  wheel(notches: number, { ctrlKey }: Held): boolean {
    const { tools } = this.#kit;
    const { kind } = tools.placing;
    if (!ctrlKey) {
      if (tools.hasBrush) tools.growBrush(notches);
      return tools.hasBrush;
    }
    // It faces the one way that its type does.
    if (kind === "startLocation" || kind === "item" || isFixed(this.#type())) return false;
    const facing = (((tools.standing.facing + notches * turn) % 360) + 360) % 360;
    tools.standing = { ...tools.standing, facing, randomFacing: false };
    return true;
  }

  press(at: Press): Drag | null {
    const { tools, view } = this.#kit;
    if (at.ctrlKey) {
      const like = view.under(at)?.thing;
      if (like) tools.placeLike(like);
      return null;
    }
    const type = this.#type();
    if (!type) return this.#things.press(at);
    const { ground } = at;
    if (!ground) return null;
    const under = (point: Point) => this.#under(type, point);
    const planted = () => {
      this.#seed++;
    };
    const ended = () => {
      this.#ended = this.#kit.mouse.ground;
    };
    const pace = this.#size > 1 ? 64 : 16;
    const shown = () => this.ghosts;
    return new Trail(this.#kit, type, { under, shown, planted, ended, pace }, at);
  }
}

/** What a trail goes by. */
type Plants = {
  /** What there is to plant with the mouse at a point. */
  under(at: Point): Planted[];
  /** How that looks where the mouse is now. */
  shown(): PlacedThing[];
  /** Something was: the next is another. */
  planted(): void;
  /** The drag has ended, and something was planted. */
  ended(): void;
  /** How far apart it looks for room, in the map's units. */
  pace: number;
};

/** Things that are put down as the mouse goes over the map with the button down. They are placed at once, all as one edit. */
class Trail implements Drag {
  readonly #kit: Kit;
  readonly #type: PlaceType;
  readonly #plants: Plants;
  readonly #queue: Queue<Planted>;
  /** Those that the view does not have yet. */
  #coming = $state.raw<readonly Planted[]>([]);
  /** Whether nothing could be put down yet. */
  #isBare = $state.raw(true);
  /** All of them so far, and the room they take. */
  readonly #spots: Spot[] = [];
  readonly #room = new Room();
  readonly #numbers: number[] = [];
  /** Where the mouse was; null while it is off the map. */
  #last: Point | null = null;

  constructor(kit: Kit, type: PlaceType, plants: Plants, from: Press) {
    this.#kit = kit;
    this.#type = type;
    this.#plants = plants;
    const { kind, typeId, owner } = kit.tools.placing;
    const trail = ++trails;
    this.#queue = new Queue(async (planted) => {
      const spots = planted.map(({ spot }) => spot);
      const { overlap } = kit.tools;
      const numbers = await kit.send(() =>
        messages.place({ kind, typeId, owner, spots, overlap, trail }),
      );
      this.#numbers.push(...(numbers ?? []));
      if (numbers && numbers.length > 0) kit.showKinds([kind]);
      void this.#drawn(planted);
      return numbers;
    });
    this.move(from);
  }

  get ghosts(): PlacedThing[] {
    if (this.#isBare) return this.#plants.shown();
    return this.#coming.slice(-mostGhosts).map(({ ghost }) => ghost);
  }

  move({ ground }: Press): void {
    const last = this.#last;
    this.#last = ground;
    // A player has one start location.
    const single = this.#kit.tools.placing.kind === "startLocation";
    if (!ground || (single && this.#spots.length > 0)) return;
    const [x, y] = last ?? ground;
    const [right, ahead] = [ground[0] - x, ground[1] - y];
    // The browser tells of a quick mouse at places far apart, and there may be room between them.
    const steps = Math.max(Math.ceil(Math.hypot(right, ahead) / this.#plants.pace), 1);
    for (let step = 1; step <= steps; step++) {
      this.#plant([x + (right * step) / steps, y + (ahead * step) / steps]);
    }
  }

  async end(): Promise<void> {
    const { drawn, inTurn } = this.#kit;
    if (this.#isBare) return;
    this.#plants.ended();
    await inTurn(async (held) => {
      await this.#queue.done();
      if (this.#numbers.length > 0) held.become(this.#numbers);
      await drawn.caughtUp();
    });
  }

  #plant(at: Point): void {
    const planted: Planted[] = [];
    for (const each of this.#plants.under(at)) {
      if (!this.#hasRoom(each)) continue;
      this.#room.add(each.ghost);
      planted.push(each);
    }
    if (planted.length === 0) return;
    this.#isBare = false;
    this.#spots.push(...planted.map(({ spot }) => spot));
    this.#coming = [...this.#coming, ...planted];
    this.#plants.planted();
    this.#queue.add(...planted);
  }

  // What takes up no or little room, or may stand in others, keeps some distance to those put down before in the drag all the same.
  #hasRoom({ ghost, spot }: Planted): boolean {
    const kit = this.#kit;
    if (isBarred(kit, ghost)) return false;
    const isFree = kit.tools.overlap || !ghost.body;
    if ((isFree || ghost.kind === "item") && crowded(this.#type, this.#spots, spot)) return false;
    return isFree || (kit.room.has(ghost) && this.#room.has(ghost));
  }

  // Those the core has placed are on the map from now on, and need no ghosts.
  async #drawn(planted: readonly Planted[]): Promise<void> {
    await this.#kit.drawn.caughtUp();
    const there = new Set(planted);
    this.#coming = this.#coming.filter((each) => !there.has(each));
  }
}
