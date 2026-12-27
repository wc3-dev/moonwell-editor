import {
  errorText,
  type HeldAbility,
  part,
  type RandomPick,
  type SharedProperties,
  type ThingProperties,
  type ThingValue,
} from "../../bridge/index.ts";
import { picked, pickedSets, same, withAt } from "../parts/chances.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";

const messages = part("terrain");

/** What of a thing can be another. */
type Values = Omit<ThingProperties, "number" | "kind" | "typeId" | "name" | "ref" | "variations">;
type Some = Partial<Values>;

/** The values that say what a thing drops, which go together. */
const dropNames: readonly string[] = ["drops", "dropTable"];

/** What a thing drops when it dies: nothing, what a table of the map has, by its number, or sets of its own. */
export type Dropping = "none" | "own" | number;

/** Those of some values whose names are among these, or are not. */
const only = (values: Some, names: readonly string[], among: boolean): Some =>
  Object.fromEntries(Object.entries(values).filter(([name]) => names.includes(name) === among));

/** Some values without the drops and picks whose type is not picked yet. */
function wholeOf(values: Some, had: Some): Some {
  const whole = { ...values };
  if (values.drops) whole.drops = pickedSets(values.drops, had.drops ?? []);
  if (values.random) {
    const list = picked(values.random.list, had.random?.list ?? []);
    whole.random = { ...values.random, list };
  }
  return whole;
}

/**
 * The values of the things chosen on the map. Each change goes to all of them at once, and is one undo. What is half made, such
 * as an ability whose type is not picked yet, waits here until it is whole.
 */
export class ChosenValues {
  readonly #editor: Pick<TerrainEditor, "drawn" | "offers">;
  readonly #args: { numbers: number[] };
  /** What was sent, until the core's answer has it: the next change starts from it. */
  #sent = $state.raw<Some>({});
  #waits = $state.raw<Some>({});
  #refused = $state.raw<{ names: string[]; why: string } | null>(null);

  constructor(editor: Pick<TerrainEditor, "drawn" | "offers">, numbers: number[]) {
    this.#editor = editor;
    this.#args = { numbers };
  }

  readonly #shared: SharedProperties | null = $derived.by(() =>
    this.#editor.offers.properties.get(this.#args),
  );

  /** What shows: the first of them, but what it does not have is another's. Null until it is known. */
  readonly now: ThingProperties | null = $derived.by(() => {
    const shown = this.#shared?.shown;
    return shown ? { ...shown, ...this.#sent, ...this.#waits } : null;
  });

  /** Why there is nothing to show; "" when there is. */
  readonly problem: string = $derived.by(() => this.#editor.offers.properties.problem(this.#args));

  readonly several: boolean = $derived.by(() => this.#args.numbers.length > 1);
  readonly oneType: boolean = $derived.by(() => this.#shared?.oneType ?? false);

  /** Whether any of them has a value. */
  has(value: ThingValue): boolean {
    return this.#shared?.has.includes(value) ?? false;
  }

  /** Whether they do not all have the same. */
  differs(value: ThingValue): boolean {
    if (value in this.#sent || value in this.#waits) return false;
    return this.#shared?.differ.includes(value) ?? false;
  }

  /** What all of them have; null when they differ in it. */
  one<Name extends ThingValue>(name: Name): Values[Name] | null {
    return this.now === null || this.differs(name) ? null : this.now[name];
  }

  /** Why the last change of any of these values was refused; "" when it was not. */
  refusal(...names: ThingValue[]): string {
    const refused = this.#refused;
    return refused && names.some((name) => refused.names.includes(name)) ? refused.why : "";
  }

  /**
   * Changes them, with what waited for it. What has a type that is not picked yet waits on, and does not keep the rest. Ends once they
   * have it.
   */
  readonly set = (values: Some): Promise<void> => {
    const names = Object.keys(values);
    const along = names.some((name) => dropNames.includes(name)) ? [...names, ...dropNames] : names;
    const all = { ...only(this.#waits, along, true), ...values };
    const had: Some = { ...this.#shared?.shown, ...this.#sent };
    const whole = wholeOf(all, had);
    const waits = !same(whole, all);
    this.#waits = { ...only(this.#waits, along, false), ...(waits ? all : {}) };
    const isNews = Object.entries(whole).some(
      ([name, value]) => !same(value, had[name as keyof Values]),
    );
    // With nothing picked at all, a thing goes on with what it had until something is.
    const isNothing =
      (whole.drops?.length === 0 && had.drops?.length === 0) ||
      (whole.random?.from === "list" && whole.random.list.length === 0);
    return waits && (isNothing || !isNews) ? Promise.resolve() : this.#send(whole);
  };

  /** Shows values that are not whole yet, and sends them with the next change of any of them. */
  readonly wait = (values: Some): void => {
    this.#waits = { ...this.#waits, ...values };
  };

  async #send(values: Some): Promise<void> {
    const { drawn, offers } = this.#editor;
    this.#sent = { ...this.#sent, ...values };
    this.#refused = null;
    try {
      await messages.setProperties({ ...this.#args, values });
      await drawn.caughtUp();
      await offers.properties.caughtUp(this.#args);
    } catch (error) {
      this.#refused = { names: Object.keys(values), why: errorText(error) };
    } finally {
      // What was sent since then for the same value stays.
      const mine = Object.entries(values).filter(
        ([name, value]) => this.#sent[name as keyof Values] === value,
      );
      this.#sent = only(
        this.#sent,
        mine.map(([name]) => name),
        false,
      );
    }
  }

  /** Puts an item in a slot of what a unit carries; none for "". */
  setItem(slot: number, id: string): void {
    const others = this.now?.items.filter((held) => held.slot !== slot) ?? [];
    const items = id ? [...others, { slot, id }] : others;
    void this.set({ items: items.toSorted((a, b) => a.slot - b.slot) });
  }

  /** Gives a unit these abilities. One whose type is not picked yet waits, and does not keep the others. */
  setAbilities(abilities: HeldAbility[]): void {
    const { abilities: had = [] } = { ...this.#shared?.shown, ...this.#sent };
    const whole = abilities.filter(({ id }) => id !== "");
    this.#waits = only(this.#waits, ["abilities"], false);
    if (whole.length < abilities.length) this.wait({ abilities });
    if (!same(whole, had)) void this.#send({ abilities: whole });
  }

  setAbility(at: number, change: Partial<HeldAbility>): void {
    this.setAbilities(withAt(this.now?.abilities ?? [], at, change));
  }

  /** Changes what one picked by chance is picked from. A list with nothing in it waits for its first type. */
  setRandom(change: Partial<RandomPick>): void {
    if (!this.now?.random) return;
    const random = { ...this.now.random, ...change };
    if (random.from === "list" && random.list.length === 0) this.wait({ random });
    else void this.set({ random });
  }

  readonly dropping: Dropping = $derived.by(() => {
    if (!this.now) return "none";
    const { dropTable, drops } = this.now;
    if (dropTable >= 0) return dropTable;
    return drops.length > 0 ? "own" : "none";
  });

  /** Has them drop something else. Sets of their own wait for the first item. */
  drop(what: Dropping): void {
    if (what === "own") {
      this.wait({ dropTable: -1, drops: [{ items: [{ id: "", percent: 100 }] }] });
    } else void this.set({ dropTable: what === "none" ? -1 : what, drops: [] });
  }
}
