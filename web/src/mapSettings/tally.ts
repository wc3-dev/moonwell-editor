/** What the players have of the technology, counted for each row of its table: a group, an object, or a level of an upgrade. */
import type { Kind, TechnologyView, TreeEntry, UpgradeState } from "../bridge/index.ts";
import { groupKeys, type Line, treeLines } from "../lists/index.ts";

/** What a player has of what a row is for; mixed when that is not the same for all of it. */
export type State = UpgradeState | "mixed";

/** A row: one of the tree's, or a level of the upgrade above it. */
export type TechLine =
  | (Line & {
      kind: Kind;
      /** For an upgrade with more than one level: whether those show. */
      levels?: boolean;
    })
  | { type: "level"; key: string; entry: TreeEntry; kind: Kind; level: number; depth: number };

/** The objects of a kind, by their tree. */
export type Listed = { kind: Kind; entries: readonly TreeEntry[] };

/** The key of an object's row, as the tree has it. */
const entryKey = (id: string): string => `e:${id}`;
const levelKey = (id: string, level: number): string => `l:${id}:${level}`;

/** What of a row a player does not have, or has from the start. */
type Counts = { unavailable: number; researched: number };

/** Says what each player has of what each row is for. */
export class Tally {
  readonly #levels: Record<string, number>;
  /** How many objects, or levels of them, a row is for. */
  readonly #totals = new Map<string, number>();
  readonly #counts = new Map<string, Map<number, Counts>>();
  /** The objects that some players do not have as the game does. */
  readonly changed = new Set<string>();

  constructor(view: TechnologyView, listed: readonly Listed[]) {
    this.#levels = view.levels;
    const keys = new Map<string, string[]>();
    for (const { kind, entries } of listed) {
      for (const entry of entries) {
        const groups = groupKeys(kind, entry);
        keys.set(entry.id, groups);
        const count = this.levelsOf(entry.id);
        for (const key of [...groups, entryKey(entry.id)]) {
          this.#totals.set(key, (this.#totals.get(key) ?? 0) + count);
        }
      }
    }
    const count = (rows: string[], players: number[], what: keyof Counts) => {
      for (const row of rows) for (const player of players) this.#count(row, player)[what]++;
    };
    for (const { id, players } of view.unavailable) {
      const groups = keys.get(id);
      if (!groups) continue;
      this.changed.add(id);
      count([...groups, entryKey(id)], players, "unavailable");
    }
    for (const { id, level, state, players } of view.upgrades) {
      const groups = keys.get(id);
      if (!groups || state === "available") continue;
      this.changed.add(id);
      count([...groups, entryKey(id), levelKey(id, level)], players, state);
    }
  }

  /** How many levels an object has: 1 for what has none. */
  levelsOf(id: string): number {
    return this.#levels[id] ?? 1;
  }

  /** What a player has of what a row is for. */
  stateOf({ key, type }: TechLine, player: number): State {
    const counts = this.#counts.get(key)?.get(player);
    if (!counts) return "available";
    const total = type === "level" ? 1 : this.#totals.get(key);
    if (counts.unavailable === total) return "unavailable";
    if (counts.researched === total) return "researched";
    return counts.unavailable + counts.researched === 0 ? "available" : "mixed";
  }

  /** What all of some players have of it. */
  stateOfAll(line: TechLine, players: readonly number[]): State {
    const [first = "available", ...others] = players.map((player) => this.stateOf(line, player));
    return others.every((state) => state === first) ? first : "mixed";
  }

  #count(row: string, player: number): Counts {
    const players = this.#counts.get(row) ?? new Map<number, Counts>();
    const counts = players.get(player) ?? { unavailable: 0, researched: 0 };
    this.#counts.set(row, players.set(player, counts));
    return counts;
  }
}

/** The rows of the table, those of one kind after those of another. An upgrade's levels stand under it once it is open. */
export function linesOf(
  listed: readonly Listed[],
  filter: string,
  isOpen: (key: string) => boolean,
  tally: Tally,
): TechLine[] {
  return listed.flatMap(({ kind, entries }) =>
    treeLines([...entries], kind, filter, isOpen).flatMap((line): TechLine[] => {
      if (line.type === "group") return [{ ...line, kind }];
      const { entry, depth, key } = line;
      const count = tally.levelsOf(entry.id);
      if (count < 2) return [{ ...line, kind }];
      const levels = isOpen(key);
      const own: TechLine = { ...line, kind, levels };
      if (!levels) return [own];
      return [
        own,
        ...Array.from(
          { length: count },
          (_, at): TechLine => ({
            type: "level",
            key: levelKey(entry.id, at + 1),
            entry,
            kind,
            level: at + 1,
            depth: depth + 1,
          }),
        ),
      ];
    }),
  );
}

/** What a click makes of a state: the next one, where an upgrade can be there from the start too. */
export function after(state: State, isUpgrade: boolean): UpgradeState {
  if (!isUpgrade) return state === "unavailable" ? "available" : "unavailable";
  const next = { available: "researched", researched: "unavailable" } as const;
  return state === "available" || state === "researched" ? next[state] : "available";
}
