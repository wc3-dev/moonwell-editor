import {
  type HeldAbility,
  type PlacedThing,
  part,
  type RandomPick,
  type ThingProperties,
  type ThingValues,
} from "../../bridge/index.ts";
import { withAt } from "./chances.ts";

const messages = part("terrain");

/** What of a thing can be another. */
type Values = Omit<ThingProperties, "number" | "kind" | "typeId" | "name" | "ref" | "variations">;

/** What a thing drops when it dies: nothing, what a table of the map has, by its number, or sets of its own. */
export type Dropping = "none" | "own" | number;

/** The one of some things that the others are shown by: the first, but a start location, which has only a player, comes last. */
export const shownOf = (things: readonly PlacedThing[]): PlacedThing | undefined =>
  things.find(({ kind }) => kind !== "startLocation") ?? things[0];

/**
 * The properties of some placed things while the user changes them. What shows is `shownOf` them; what is changed goes to all
 * of them, and what is left alone stays each one's own.
 */
export class Properties {
  readonly numbers: number[];
  readonly several: boolean;
  readonly #read: () => ThingProperties | null;
  #changes = $state.raw<Partial<Values>>({});

  /** @param read What the core has of the one shown; null until it is known. */
  constructor(things: readonly PlacedThing[], read: () => ThingProperties | null) {
    this.numbers = things.map(({ number }) => number);
    this.several = things.length > 1;
    this.#read = read;
  }

  /** Them as they are to be; null until they are known. */
  readonly now: ThingProperties | null = $derived.by(() => {
    const read = this.#read();
    return read && { ...read, ...this.#changes };
  });

  /** Whether they are doodads or destructables, which have a size and a height. */
  readonly isDoodad = $derived.by(
    () => this.now?.kind === "doodad" || this.now?.kind === "destructable",
  );
  /** Whether they are units of a type, and not picked by chance. */
  readonly isUnit = $derived.by(() => this.now?.kind === "unit" && !this.now.random);
  /** The game takes a unit whose id starts with a capital for a hero. */
  readonly isHero = $derived.by(() => this.isUnit && /^[A-Z]/.test(this.now?.typeId ?? ""));
  readonly canDrop = $derived.by(
    () => this.now?.kind === "unit" || this.now?.kind === "destructable",
  );

  readonly set = (values: Partial<Values>): void => {
    this.#changes = { ...this.#changes, ...values };
  };

  /** Puts an item in a slot of what a unit carries; none for "". */
  setItem(slot: number, id: string): void {
    const others = this.now?.items.filter((held) => held.slot !== slot) ?? [];
    const items = id ? [...others, { slot, id }] : others;
    this.set({ items: items.toSorted((a, b) => a.slot - b.slot) });
  }

  setAbility(at: number, change: Partial<HeldAbility>): void {
    this.set({ abilities: withAt(this.now?.abilities ?? [], at, change) });
  }

  setRandom(change: Partial<RandomPick>): void {
    if (this.now?.random) this.set({ random: { ...this.now.random, ...change } });
  }

  readonly dropping: Dropping = $derived.by(() => {
    if (!this.now) return "none";
    const { dropTable, drops } = this.now;
    if (dropTable >= 0) return dropTable;
    return drops.length > 0 ? "own" : "none";
  });

  drop(what: Dropping): void {
    if (what === "own") {
      this.set({ dropTable: -1, drops: [{ items: [{ id: "", percent: 100 }] }] });
    } else this.set({ dropTable: what === "none" ? -1 : what, drops: [] });
  }

  /** Whether anything was changed. */
  get changed(): boolean {
    return Object.keys(this.#changes).length > 0;
  }

  /** Sends what was changed. An ability that was added and never picked is none. */
  readonly send = (): Promise<unknown> => {
    const { abilities, ...others } = this.#changes;
    const picked = abilities && { abilities: abilities.filter(({ id }) => id !== "") };
    const values: ThingValues = { ...others, ...picked };
    return messages.setProperties({ numbers: this.numbers, values });
  };
}
