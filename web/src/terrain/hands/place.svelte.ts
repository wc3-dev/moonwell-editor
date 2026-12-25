import { type PlacedThing, type PlaceType, part } from "../../bridge/index.ts";
import type { Kit } from "../kit.ts";
import { crowded, ghostOf, isOn, type Spot, seeded, spotsUnder } from "../placing.ts";
import { type Drag, type Hand, mostGhosts, type Point, type Press } from "./hand.ts";
import type { ThingsHand } from "./things.svelte.ts";

const messages = part("terrain");

/**
 * The Place tools: a click puts down the type chosen, which shows under the mouse before. A drag of doodads or destructables
 * leaves a trail of them. On a thing that is there already the mouse does what it does with the Select tools, unless a brush
 * of several is in hand.
 */
export class PlaceHand implements Hand {
  readonly #kit: Kit;
  readonly #things: ThingsHand;
  readonly #type: () => PlaceType | null;
  // What the next click leaves to chance. It is the same while the mouse moves.
  #seed = $state.raw(Math.floor(Math.random() * 2 ** 32));

  /** @param type The type chosen; null while there is none. */
  constructor(kit: Kit, things: ThingsHand, type: () => PlaceType | null) {
    this.#kit = kit;
    this.#things = things;
    this.#type = type;
  }

  get #trails(): boolean {
    const { kind } = this.#kit.tools.placing;
    return kind === "doodad" || kind === "destructable";
  }

  get #size(): number {
    return this.#trails ? this.#kit.tools.spread.size : 1;
  }

  /** Where a click at a point puts things on the map, but for those too near to some that are placed with them. */
  #spotsAt(type: PlaceType, at: Point, placed: readonly Spot[] = []): Spot[] {
    const { spread, standing } = this.#kit.tools;
    const { edges } = this.#kit.view;
    const brush = { ...spread, size: this.#size };
    const spots = spotsUnder(type, standing, at, brush, seeded(this.#seed));
    return spots.filter((spot) => (!edges || isOn(edges, spot)) && !crowded(type, placed, spot));
  }

  #ghostsOf(type: PlaceType, spots: readonly Spot[]): PlacedThing[] {
    const { view } = this.#kit;
    return spots
      .slice(-mostGhosts)
      .map((spot) => ghostOf(type, spot, view.groundAt(spot.x, spot.y)))
      .filter((ghost) => ghost !== null);
  }

  get ghosts(): PlacedThing[] {
    const type = this.#type();
    const { ground, over } = this.#kit.mouse;
    if (!type || !ground || (over?.what === "thing" && this.#size === 1)) return [];
    return this.#ghostsOf(type, this.#spotsAt(type, ground));
  }

  press(at: Press): Drag | null {
    const type = this.#type();
    if (!type) return this.#things.press(at);
    const { ground } = at;
    const thing = this.#size > 1 ? null : this.#kit.view.under(at)?.thing;
    if (thing) return this.#things.pressThing(thing, at);
    return ground && this.#plant(type, ground);
  }

  #plant(type: PlaceType, from: Point): Drag {
    const { chosen, drawn, send, tools } = this.#kit;
    const { kind, typeId, owner } = tools.placing;
    const trails = this.#trails;
    let spots = $state.raw(this.#spotsAt(type, from));
    this.#seed++;
    const ghosts = $derived(this.#ghostsOf(type, spots));
    return {
      get ghosts() {
        return ghosts;
      },
      move: ({ ground }) => {
        const more = ground && trails ? this.#spotsAt(type, ground, spots) : [];
        if (more.length === 0) return;
        spots = [...spots, ...more];
        this.#seed++;
      },
      end: async () => {
        const numbers = await send(() => messages.place({ kind, typeId, owner, spots }));
        if (numbers) chosen.choose(numbers);
        await drawn.caughtUp();
      },
    };
  }
}
