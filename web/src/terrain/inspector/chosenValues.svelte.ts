import {
  type DropSet,
  errorText,
  type HeldAbility,
  part,
  type RandomPick,
  type SharedProperties,
  type ThingProperties,
  type ThingValue,
} from "../../bridge/index.ts";
import { keptSets, picked, pickedSets, same, withAt } from "../parts/chances.ts";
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
  if (values.random?.from === "list") {
    const list = picked(values.random.list, had.random?.list ?? []);
    whole.random = { ...values.random, list };
  }
  return whole;
}

/** What of a value counts for the map: a pick has a level, a group or a list of its own, and a set with nothing in it is none. */
function counting(name: string, { [name as keyof Some]: value, drops, random }: Some): unknown {
  if (name === "drops") return drops && keptSets(drops);
  if (name !== "random" || !random) return value;
  const { from, level, class: number, group, position, list } = random;
  return { any: [from, level, number], group: [from, group, position], list: [from, list] }[from];
}

/**
 * The values of the things chosen on the map. Each change goes to all of them at once, and is one undo. What is half made, such
 * as an ability whose type is not picked yet, waits here until it is whole.
 */
export class ChosenValues {
  readonly #editor: Pick<TerrainEditor, "drawn" | "offers" | "sayWhy">;
  readonly #args: { numbers: number[] };
  /** What was sent, until the core's answer has it: the next change starts from it. */
  #sent = $state.raw<Some>({});
  /** What is half made, and what the map had of each of its values when it was made. */
  #waits = $state.raw<{ values: Some; from: Some }>({ values: {}, from: {} });
  #refused = $state.raw<{ names: string[]; why: string } | null>(null);
  /** Whether they are off the page. */
  #isGone = false;

  /** Made while the component that shows them starts. */
  constructor(editor: Pick<TerrainEditor, "drawn" | "offers" | "sayWhy">, numbers: number[]) {
    this.#editor = editor;
    this.#args = { numbers };
    // It does not come back with a redo.
    $effect(() => {
      const [waiting, all] = [this.#waiting, this.#waits.values];
      if (this.#shared && !same(waiting, all)) this.#letWait({}, {}, []);
    });
    $effect(() => () => {
      this.#isGone = true;
    });
  }

  readonly #shared: SharedProperties | null = $derived.by(() =>
    this.#editor.offers.properties.get(this.#args),
  );

  /** What the map has, or has once the core has taken what was sent. */
  readonly #had: Some = $derived.by(() => ({ ...this.#shared?.shown, ...this.#sent }));

  /** What waits, but for values of which the map has others by now: those, such as an undo's, take its place. */
  readonly #waiting: Some = $derived.by(() => {
    const { values, from } = this.#waits;
    const others = Object.keys(values).filter(
      (name) => !same(counting(name, from), counting(name, this.#had)),
    );
    const gone = others.some((name) => dropNames.includes(name)) ? dropNames : [];
    return only(values, [...others, ...gone], false);
  });

  /** What shows: the first of them, but what it does not have is another's. Null until it is known. */
  readonly now: ThingProperties | null = $derived.by(() => {
    const shown = this.#shared?.shown;
    return shown ? { ...shown, ...this.#sent, ...this.#waiting } : null;
  });

  /** Why there is nothing to show; "" when there is. */
  readonly problem: string = $derived.by(() => this.#editor.offers.properties.problem(this.#args));

  readonly several: boolean = $derived.by(() => this.#args.numbers.length > 1);
  readonly oneType: boolean = $derived.by(() => this.#shared?.oneType ?? false);

  /** Whether any of them has a value. */
  has(value: ThingValue): boolean {
    return this.#shared?.has.includes(value) ?? false;
  }

  /** Whether they do not all have the same. What waits is only on the page, so they still differ. */
  differs(value: ThingValue): boolean {
    if (value in this.#sent) return false;
    return this.#shared?.differ.includes(value) ?? false;
  }

  /** Whether they differ in a value, of which nothing is half made: a list shows none of its choices then, so each can be picked. */
  isOpen(value: ThingValue): boolean {
    return this.differs(value) && !(value in this.#waiting);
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
    const all = { ...only(this.#waiting, along, true), ...values };
    const had = this.#had;
    const whole = wholeOf(all, had);
    const waits = !same(whole, all);
    const isNews = Object.entries(whole).some(
      ([name, value]) => !same(value, had[name as keyof Values]),
    );
    // With nothing picked at all, a thing goes on with what it had until something is.
    const isNothing =
      (whole.drops?.length === 0 && had.drops?.length === 0) ||
      (whole.random?.from === "list" && whole.random.list.length === 0);
    const stays = waits && (isNothing || !isNews);
    const before = this.#waits;
    this.#letWait(waits ? all : {}, stays ? had : { ...had, ...whole }, along);
    return stays ? Promise.resolve() : this.#send(whole, before);
  };

  /** Shows values that are not whole yet, and sends them with the next change of any of them. */
  readonly wait = (values: Some): void => this.#letWait(values, this.#had, Object.keys(values));

  /**
   * Has values wait in the place of what waits under some names.
   * @param from What the map has of them, or has once it has what is sent along.
   */
  #letWait(values: Some, from: Some, names: readonly string[]): void {
    const others = only(this.#waiting, names, false);
    const [mine, theirs] = [Object.keys(values), Object.keys(others)];
    this.#waits = {
      values: { ...others, ...values },
      from: { ...only(this.#waits.from, theirs, true), ...only(from, mine, true) },
    };
  }

  /** @param before What waited before these values were changed, which does so again when the core refuses them. */
  async #send(values: Some, before = this.#waits): Promise<void> {
    const { drawn, offers, sayWhy } = this.#editor;
    const waits = this.#waits;
    this.#sent = { ...this.#sent, ...values };
    this.#refused = null;
    try {
      await messages.setProperties({ ...this.#args, values });
      await drawn.caughtUp();
      await offers.properties.caughtUp(this.#args);
      this.#goOnFrom(values);
    } catch (error) {
      this.#refused = { names: Object.keys(values), why: errorText(error) };
      if (this.#waits === waits) this.#waits = before;
      // There is no value left to say it at.
      if (this.#isGone) sayWhy(error);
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

  /**
   * Has the ability without a type that waits beside those just sent wait on beside those that the map has now: the core gives one no
   * higher level than it can have.
   */
  #goOnFrom({ abilities: sent }: Some): void {
    const { values, from } = this.#waits;
    const has = this.#shared?.shown.abilities;
    if (!sent || !values.abilities || from.abilities !== sent || !has) return;
    const idsOf = (abilities: readonly HeldAbility[]) => abilities.map(({ id }) => id);
    if (!same(idsOf(sent), idsOf(has))) return;
    let at = 0;
    const abilities = values.abilities.map((each) => (each.id === "" ? each : (has[at++] ?? each)));
    this.#waits = { values: { ...values, abilities }, from: { ...from, abilities: has } };
  }

  /** Puts an item in a slot of what a unit carries; none for "". */
  setItem(slot: number, id: string): void {
    const others = this.now?.items.filter((held) => held.slot !== slot) ?? [];
    const items = id ? [...others, { slot, id }] : others;
    void this.set({ items: items.toSorted((a, b) => a.slot - b.slot) });
  }

  /** Gives a unit these abilities. One whose type is not picked yet waits, and does not keep the others. */
  setAbilities(abilities: HeldAbility[]): void {
    const whole = abilities.filter(({ id }) => id !== "");
    const before = this.#waits;
    const waits = whole.length < abilities.length ? { abilities } : {};
    this.#letWait(waits, { abilities: whole }, ["abilities"]);
    if (!same(whole, this.#had.abilities ?? [])) void this.#send({ abilities: whole }, before);
  }

  setAbility(at: number, change: Partial<HeldAbility>): void {
    this.setAbilities(withAt(this.now?.abilities ?? [], at, change));
  }

  /** Changes what one picked by chance is picked from. A list with nothing in it waits for its first type. */
  setRandom(change: Partial<RandomPick>): void {
    if (!this.now?.random) return;
    const asked = { ...this.now.random, ...change };
    const random = { ...asked, list: asked.from === "list" ? asked.list : [] };
    if (random.from === "list" && random.list.length === 0) this.wait({ random });
    else void this.set({ random });
  }

  readonly dropping: Dropping = $derived.by(() => {
    if (!this.now) return "none";
    const { dropTable, drops } = this.now;
    if (dropTable >= 0) return dropTable;
    return drops.length > 0 ? "own" : "none";
  });

  /**
   * Changes the sets of their own. While one of those has an item whose type is not picked yet, and the rest is what they had, that is
   * nothing to send: all of them go on with what they drop.
   */
  setDrops(drops: DropSet[]): void {
    const values = { dropTable: -1, drops };
    const had = this.#had.drops ?? [];
    const whole = pickedSets(drops, had);
    if (!("drops" in this.#waiting) || !same(keptSets(whole), keptSets(had))) void this.set(values);
    else if (same(whole, drops)) this.#letWait({}, {}, dropNames);
    else this.wait(values);
  }

  /** Has them drop something else. Sets of their own are those that the first has, or wait for the first item. */
  drop(what: Dropping): void {
    if (what === "own" && this.dropping === "own") {
      void this.set({ dropTable: -1, drops: this.now?.drops ?? [] });
    } else if (what === "own") {
      this.wait({ dropTable: -1, drops: [{ items: [{ id: "", percent: 100 }] }] });
    } else void this.set({ dropTable: what === "none" ? -1 : what, drops: [] });
  }
}
