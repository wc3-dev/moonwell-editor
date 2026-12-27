import {
  type DropSet,
  errorText,
  type ItemTable,
  type MapTables,
  part,
  type RandomGroup,
} from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { newGroup, pickedSets, same, withAt } from "./parts/chances.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

const messages = part("terrain");

export type TableKind = "itemTable" | "randomGroup";

/** An item table or a random group of the map, by its number. */
export type TableMark = { kind: TableKind; number: number };

/**
 * The map's item tables, which placed things can drop from, and its random groups, whose lines the game picks from when it
 * starts. Each change is sent at once and is one undo.
 */
export class Tables {
  readonly #editor: Pick<TerrainEditor, "chosen" | "drawn" | "edit" | "offers">;
  /** What was sent, until the core's answer has it: the next change starts from it. */
  #sent = $state.raw<MapTables | null>(null);
  /** The sets of the table chosen, with an item whose type is not picked yet. */
  #waits = $state.raw<{ number: number; sets: DropSet[] } | null>(null);
  /** Why the core refused the last change, and of which of them. */
  #refused = $state.raw<{ of: TableMark | null; why: string } | null>(null);
  /** Goes up with each map: what comes of the one before is not for the next. */
  #map = 0;

  constructor(editor: Pick<TerrainEditor, "chosen" | "drawn" | "edit" | "offers">) {
    this.#editor = editor;
  }

  /** All of them; null until they are known. */
  readonly now: MapTables | null = $derived.by(
    () => this.#sent ?? this.#editor.offers.tables.get({}),
  );

  /** The item table chosen; null for none. */
  readonly itemTable: ItemTable | null = $derived.by(() => {
    const number = this.#chosen("itemTable");
    const table = this.now?.items.find((each) => each.number === number);
    if (!table) return null;
    return this.#waits?.number === number ? { ...table, sets: this.#waits.sets } : table;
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
    const made = await this.#editor.edit(() => messages.setTables({ ...now, ...more }));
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
    void this.#editor.edit(() => messages.setTables(without));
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
    this.#waits = isWhole ? null : { number, sets: change.sets };
    if (!isWhole && same(sets, had)) return Promise.resolve(true);
    return this.#send({ ...this.now, items: withAt(items, at, { ...change, sets }) });
  };

  /** Shows sets with an item whose type is not picked yet, and sends them once it is. */
  readonly wait = (sets: DropSet[]): void => {
    if (this.itemTable) this.#waits = { number: this.itemTable.number, sets };
  };

  /** Changes the random group chosen. */
  readonly setGroup = (change: Partial<RandomGroup>): Promise<boolean> => {
    if (!this.now || !this.randomGroup) return Promise.resolve(false);
    const { groups } = this.now;
    const at = groups.findIndex(({ number }) => number === this.randomGroup?.number);
    return this.#send({ ...this.now, groups: withAt(groups, at, change) });
  };

  async #send(tables: MapTables): Promise<boolean> {
    const { chosen, drawn, offers } = this.#editor;
    const { table } = chosen;
    const map = this.#map;
    this.#sent = tables;
    this.#refused = null;
    try {
      await messages.setTables(tables);
      await drawn.caughtUp();
      await offers.tables.caughtUp({});
      return true;
    } catch (error) {
      if (map === this.#map) this.#refused = { of: table, why: errorText(error) };
      return false;
    } finally {
      if (this.#sent === tables) this.#sent = null;
    }
  }
}
