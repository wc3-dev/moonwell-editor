import {
  FromMap,
  type Kind,
  part,
  type TechnologyKind,
  type TechnologyView,
  type UpgradeState,
} from "../bridge/index.ts";
import { clicked, type Held, type Shell, tried } from "../controls/index.ts";
import { customKey, groupKeys, type ObjectLists, standardKey } from "../lists/index.ts";
import { settingParts } from "./parts.ts";
import { type Section, technologyOf } from "./sections.ts";
import { after, type Listed, linesOf, type State, Tally, type TechLine } from "./tally.ts";

const messages = part("mapSettings");

const kindsOf: Record<TechnologyKind, readonly Kind[]> = {
  techtree: ["unit", "item"],
  abilities: ["ability"],
  upgrades: ["upgrade"],
};

/** The units, items, abilities and upgrades that players do not have, or have from the start: a table of all of them by the players. */
export class Technology {
  /** What the table is filtered by, and whether only what the map changes shows. */
  filter = $state("");
  changedOnly = $state(false);
  /** Whether the user asked for the filter, until it has the cursor. */
  asksFilter = $state(false);
  /** The rows that the user opened or closed, by their keys. */
  toggled = $state<Record<string, boolean>>({});
  /** The rows chosen, by their keys, and the one that the keys go on from. */
  #chosen = $state.raw<string[]>([]);
  last = $state.raw<string | null>(null);
  /** The column that the keys are at: 0 for that of all players, and then theirs. */
  column = $state(0);

  #turning = Promise.resolve(true);

  readonly #shell: Shell;
  readonly #lists: ObjectLists;
  readonly #page: { readonly section: Section };
  readonly #view: FromMap<object, TechnologyView>;

  readonly view: TechnologyView | null = $derived.by(() => this.#view.get({}));

  /** What of the technology shows; null while another section does. */
  readonly kind: TechnologyKind | null = $derived.by(() => technologyOf(this.#page.section));

  readonly #listed: Listed[] = $derived.by(() => this.#listedOf(this.kind));

  readonly tally: Tally | null = $derived.by(() => this.view && new Tally(this.view, this.#listed));

  /** The rows; null until they are there. */
  readonly lines: TechLine[] | null = $derived.by(() => {
    const { tally, changedOnly } = this;
    if (!tally || !this.kind || kindsOf[this.kind].some((kind) => !this.#lists.of(kind)))
      return null;
    const listed = changedOnly
      ? this.#listed.map(({ kind, entries }) => ({
          kind,
          entries: entries.filter(({ id }) => tally.changed.has(id)),
        }))
      : this.#listed;
    return linesOf(listed, this.filter, this.isOpen, tally);
  });

  /** The rows chosen that show. */
  readonly chosen: readonly string[] = $derived.by(() => {
    const shown = new Set(this.lines?.map(({ key }) => key));
    return this.#chosen.filter((key) => shown.has(key));
  });

  /** @param page Says which section shows. */
  constructor(shell: Shell, lists: ObjectLists, page: { readonly section: Section }) {
    this.#shell = shell;
    this.#lists = lists;
    this.#page = page;
    this.#view = new FromMap(shell, [...settingParts, "objects"], () => messages.technology());
  }

  get problem(): string {
    return (
      this.#view.problem({}) ||
      (this.kind && kindsOf[this.kind].map((kind) => this.#lists.problem(kind)).find(Boolean)) ||
      (this.view?.readOnly ?? "")
    );
  }

  get editable(): boolean {
    return this.view?.readOnly === null;
  }

  #listedOf(technology: TechnologyKind | null): Listed[] {
    return (technology ? kindsOf[technology] : []).map((kind) => ({
      kind,
      entries: this.#lists.shown(kind) ?? [],
    }));
  }

  isCustom(kind: TechnologyKind): boolean {
    return this.view?.custom.includes(kind) ?? false;
  }

  // What shows.

  readonly isOpen = (key: string): boolean => {
    const kinds = this.kind ? kindsOf[this.kind] : [];
    return (
      this.toggled[key] ??
      (this.changedOnly && !key.startsWith("e:")
        ? true
        : kinds.some((kind) => key === customKey(kind) || key === standardKey(kind)))
    );
  };

  readonly toggle = (key: string): void => {
    this.toggled[key] = !this.isOpen(key);
  };

  readonly closeAll = (): void => {
    this.toggled = Object.fromEntries(
      this.#listed.flatMap(({ kind, entries }) => {
        const [heads, groups] = [[customKey(kind), standardKey(kind)], new Set<string>()];
        for (const entry of entries) {
          for (const key of groupKeys(kind, entry)) if (!heads.includes(key)) groups.add(key);
        }
        return [...groups].map((key) => [key, false] as const);
      }),
    );
  };

  readonly openAll = (): void => {
    this.toggled = Object.fromEntries(
      this.#listed.flatMap(({ kind, entries }) =>
        entries.flatMap((entry) => groupKeys(kind, entry)).map((key) => [key, true] as const),
      ),
    );
  };

  // What is chosen.

  readonly pick = (key: string, held?: Held): void => {
    const list = this.lines?.map((line) => line.key) ?? [];
    this.#chosen = clicked(list, this.chosen, this.last, key, held);
    if (!held?.shiftKey || this.last === null || !list.includes(this.last)) this.last = key;
  };

  isChosen(key: string): boolean {
    return this.chosen.includes(key);
  }

  /** The rows that an edit in one is for: all that are chosen when that is one of them. */
  rowsWith(line: TechLine): TechLine[] {
    if (!this.isChosen(line.key)) return [line];
    return this.lines?.filter(({ key }) => this.isChosen(key)) ?? [line];
  }

  // Editing.

  /** The players of a column. */
  playersOf(column: number): number[] {
    const { players = [] } = this.view ?? {};
    const one = players[column - 1];
    return one === undefined ? players : [one];
  }

  /** What the players of a column have of what a row is for. */
  stateOf(line: TechLine, column: number): State {
    return this.tally?.stateOfAll(line, this.playersOf(column)) ?? "available";
  }

  /** Gives the players of a column the next state of what a row is for, or takes it from them. */
  readonly turn = (line: TechLine, column: number): Promise<boolean> => {
    const { kind } = this;
    const players = this.playersOf(column);
    const edit = this.#editOf(line, column);
    // A second press right after goes on from what the first makes of it. Another section can show by then.
    this.#turning = this.#turning.then(() => {
      const tally =
        this.kind === kind ? this.tally : this.view && new Tally(this.view, this.#listedOf(kind));
      return this.#make(
        edit,
        after(tally?.stateOfAll(line, players) ?? "available", kind === "upgrades"),
      );
    });
    return this.#turning;
  };

  readonly set = (line: TechLine, column: number, state: UpgradeState): Promise<boolean> =>
    this.#make(this.#editOf(line, column), state);

  #make(edit: (state: UpgradeState) => Promise<unknown>, state: UpgradeState): Promise<boolean> {
    return tried(this.#shell, async () => {
      await edit(state);
      await this.#view.caughtUp({});
    });
  }

  /** What gives the players of a column a state of what a row is for, as the rows show now. */
  #editOf(line: TechLine, column: number): (state: UpgradeState) => Promise<unknown> {
    const { kind } = this;
    if (!kind || !this.editable) return async () => {};
    const players = this.playersOf(column);
    const rows = this.rowsWith(line);
    if (kind !== "upgrades") {
      const ids = [...new Set(rows.flatMap((row) => this.#idsOf(row)))];
      return (state) => messages.setTech({ kind, ids, players, available: state === "available" });
    }
    const whole = new Set(rows.flatMap((row) => (row.type === "level" ? [] : this.#idsOf(row))));
    const levels = rows.flatMap((row) =>
      row.type === "level" && !whole.has(row.entry.id)
        ? [{ id: row.entry.id, level: row.level }]
        : [],
    );
    const upgrades = [...[...whole].map((id) => ({ id })), ...levels];
    return (state) => messages.setUpgrades({ upgrades, players, state });
  }

  /** The objects that a row is for: those of a group as the filter leaves it. */
  #idsOf(line: TechLine): string[] {
    if (line.type !== "group") return [line.entry.id];
    const wanted = this.filter.trim().toLowerCase();
    return this.#listed
      .filter(({ kind }) => kind === line.kind)
      .flatMap(({ kind, entries }) =>
        entries.filter(
          (entry) =>
            groupKeys(kind, entry).includes(line.key) &&
            (!this.changedOnly || this.tally?.changed.has(entry.id)) &&
            (wanted === "" ||
              `${entry.id}\n${entry.name} ${entry.suffix}`.toLowerCase().includes(wanted)),
        ),
      )
      .map(({ id }) => id);
  }
}
