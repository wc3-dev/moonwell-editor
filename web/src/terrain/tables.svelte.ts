import {
  type DropSet,
  errorText,
  type ItemTable,
  type MapTables,
  part,
  type RandomGroup,
} from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { keptSets, newGroup, pickedSets, same, withAt, withoutPosition } from "./parts/chances.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

const messages = part("terrain");

export type TableKind = "itemTable" | "randomGroup";

/** An item table or a random group of the map, by its number. */
export type TableMark = { kind: TableKind; number: number };

/** What waited before a change, what sends it in place of all tables, and what says why it is refused. */
type Sending = {
  before?: { number: number; sets: DropSet[]; from: DropSet[] } | null;
  ask?: () => Promise<unknown>;
  say?: (error: unknown) => void;
};

/**
 * The map's item tables, which placed things can drop from, and its random groups, whose lines the game picks from when it
 * starts. Each change is sent at once and is one undo.
 */
export class Tables {
  readonly #editor: Pick<TerrainEditor, "chosen" | "drawn" | "offers" | "sayWhy">;
  /** What was sent, until the core's answer has it: the next change starts from it. */
  #sent = $state.raw<MapTables | null>(null);
  /** The sets of a table with an item whose type is not picked yet, and those of the map's that they were made from. */
  #waits = $state.raw<{ number: number; sets: DropSet[]; from: DropSet[] } | null>(null);
  /** Why the core refused the last change, and of which of them. */
  #refused = $state.raw<{ of: TableMark | null; why: string } | null>(null);
  /** Goes up with each map: what comes of the one before is not for the next. */
  #map = 0;

  constructor(editor: Pick<TerrainEditor, "chosen" | "drawn" | "offers" | "sayWhy">) {
    this.#editor = editor;
  }

  /** All of them; null until they are known. */
  readonly now: MapTables | null = $derived.by(
    () => this.#sent ?? this.#editor.offers.tables.get({}),
  );

  /** What waits, as long as the map has what it was made from: another value there, such as an undo's, takes its place. */
  readonly #waiting = $derived.by(() => {
    const waits = this.#waits;
    const table = this.now?.items.find(({ number }) => number === waits?.number);
    return waits && table && same(keptSets(table.sets), keptSets(waits.from)) ? waits : null;
  });

  /** The item table chosen; null for none. */
  readonly itemTable: ItemTable | null = $derived.by(() => {
    const number = this.#chosen("itemTable");
    const table = this.now?.items.find((each) => each.number === number);
    if (!table) return null;
    return this.#waiting?.number === number ? { ...table, sets: this.#waiting.sets } : table;
  });

  /** The random group chosen; null for none. */
  readonly randomGroup: RandomGroup | null = $derived.by(() => {
    const number = this.#chosen("randomGroup");
    return this.now?.groups.find((each) => each.number === number) ?? null;
  });

  /** Why the core refused the last change of the one chosen; "" when it did not. */
  readonly refused: string = $derived.by(() => {
    const { table } = this.#editor.chosen;
    const refused = this.#refused;
    const isIts = refused?.of?.kind === table?.kind && refused?.of?.number === table?.number;
    return refused && isIts ? refused.why : "";
  });

  /** Lets go of what waits once the map has other values, while the page that calls it shows. It does not come back with a redo. */
  follow(): void {
    $effect(() => {
      if (this.now && !this.#waiting) this.#waits = null;
    });
  }

  /** Lets go of what is of the map that was open. */
  forget(): void {
    this.#map++;
    this.#sent = null;
    this.#waits = null;
    this.#refused = null;
  }

  /** Whether one of them is chosen, and still there. */
  get areChosen(): boolean {
    return this.itemTable !== null || this.randomGroup !== null;
  }

  #chosen(kind: TableKind): number | null {
    const { table } = this.#editor.chosen;
    return table?.kind === kind ? table.number : null;
  }

  /** Makes another one, and gives its number; null when the core refuses it. */
  async add(kind: TableKind): Promise<number | null> {
    const { now } = this;
    if (!now) return null;
    const { items, groups } = now;
    const same: readonly { number: number }[] = kind === "itemTable" ? items : groups;
    const number = same.reduce((most, each) => Math.max(most, each.number), -1) + 1;
    const others = { number: number + 1 };
    const more: Partial<MapTables> =
      kind === "itemTable"
        ? { items: [...items, { number, name: t("terrain.tables.newTable", others), sets: [] }] }
        : { groups: [...groups, newGroup(number, t("terrain.tables.newGroup", others))] };
    const made = await this.#send({ ...now, ...more }, { say: this.#editor.sayWhy });
    return made ? number : null;
  }

  /** Takes the one chosen off the map. What dropped from it drops nothing then. */
  readonly remove = (): void => {
    const { now, itemTable, randomGroup } = this;
    if (!now || !this.areChosen) return;
    const without = {
      items: now.items.filter(({ number }) => number !== itemTable?.number),
      groups: now.groups.filter(({ number }) => number !== randomGroup?.number),
    };
    void this.#send(without, { say: this.#editor.sayWhy });
  };

  /** Changes the item table chosen, with what waited for it. An item whose type is not picked yet waits on. */
  readonly setTable = (change: Partial<ItemTable>): Promise<boolean> => {
    if (!this.now || !this.itemTable) return Promise.resolve(false);
    const { items } = this.now;
    const { number } = this.itemTable;
    const at = items.findIndex((each) => each.number === number);
    if (!change.sets) return this.#send({ ...this.now, items: withAt(items, at, change) });
    const had = items[at]?.sets ?? [];
    const sets = pickedSets(change.sets, had);
    const isWhole = same(sets, change.sets);
    const before = this.#waiting;
    this.#waits = isWhole ? null : { number, sets: change.sets, from: sets };
    if (!isWhole && same(sets, had)) return Promise.resolve(true);
    return this.#send({ ...this.now, items: withAt(items, at, { ...change, sets }) }, { before });
  };

  /** Shows sets with an item whose type is not picked yet, and sends them once it is. */
  readonly wait = (sets: DropSet[]): void => {
    const number = this.itemTable?.number;
    const table = this.now?.items.find((each) => each.number === number);
    if (table) this.#waits = { number: table.number, sets, from: table.sets };
  };

  /** Changes the random group chosen. */
  readonly setGroup = (change: Partial<RandomGroup>): Promise<boolean> => {
    if (!this.now || !this.randomGroup) return Promise.resolve(false);
    const { groups } = this.now;
    const at = groups.findIndex(({ number }) => number === this.randomGroup?.number);
    return this.#send({ ...this.now, groups: withAt(groups, at, change) });
  };

  /**
   * Takes a position out of the random group chosen. The core has to know which: what is picked from a later one goes on so, and all
   * things name one by its place.
   */
  readonly removePosition = (position: number): Promise<boolean> => {
    if (!this.now || !this.randomGroup) return Promise.resolve(false);
    const { groups } = this.now;
    const { number } = this.randomGroup;
    const without = groups.map((group) =>
      group.number === number ? { ...group, ...withoutPosition(group, position) } : group,
    );
    const ask = () => messages.removePosition({ group: number, position });
    return this.#send({ ...this.now, groups: without }, { ask });
  };

  /**
   * Shows tables that another change makes, and has the core take that.
   * @param before What waited before the change, which does so again when the core refuses it.
   * @param say Says why the core refused it, of what is no value of the one chosen; without, that shows at the values.
   */
  async #send(
    tables: MapTables,
    { before = this.#waits, ask = () => messages.setTables(tables), say }: Sending = {},
  ): Promise<boolean> {
    const { chosen, drawn, offers } = this.#editor;
    const waits = this.#waits;
    const { table } = chosen;
    const map = this.#map;
    this.#sent = tables;
    this.#refused = null;
    try {
      await ask();
      await drawn.caughtUp();
      await offers.tables.caughtUp({});
      return true;
    } catch (error) {
      if (map === this.#map) {
        if (say) say(error);
        else this.#refused = { of: table, why: errorText(error) };
        // It is let go of too while its table seems to be gone.
        if (this.#waits === waits || !this.#waits) this.#waits = before;
      }
      return false;
    } finally {
      if (this.#sent === tables) this.#sent = null;
    }
  }
}
