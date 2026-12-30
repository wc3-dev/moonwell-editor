import type { Chance, DropSet, GroupLine, GroupPosition, RandomGroup } from "../../bridge/index.ts";

/** What is left of 100 percent; less than 0 when there is too much. */
export const percentLeft = (chances: readonly { percent: number }[]): number =>
  chances.reduce((left, { percent }) => left - percent, 100);

/** A list with something else in the place of one of it. */
export const withAt = <Value>(
  list: readonly Value[],
  at: number,
  change: Partial<Value>,
): Value[] => list.map((each, index) => (index === at ? { ...each, ...change } : each));

/**
 * Those of some chances whose type is picked: one that the user has just added is nothing for the map yet. A map's own file can have
 * chances of nothing, and then all of them stay.
 * @param had What the map has.
 */
export const picked = (chances: readonly Chance[], had: readonly Chance[]): Chance[] =>
  chances.filter(({ id }) => id !== "" || had.some((own) => own.id === ""));

/** The same of sets, without those in which nothing is picked. */
export function pickedSets(sets: readonly DropSet[], had: readonly DropSet[]): DropSet[] {
  const own = had.flatMap(({ items }) => items);
  return sets.flatMap(({ items }) => {
    const left = picked(items, own);
    return left.length > 0 || items.length === 0 ? [{ items: left }] : [];
  });
}

/** Whether two values that go over the bridge are the same. */
export const same = (one: unknown, other: unknown): boolean =>
  JSON.stringify(one) === JSON.stringify(other);

/** The sets that the map keeps: one with nothing in it is none. */
export const keptSets = (sets: readonly DropSet[]): DropSet[] =>
  sets.filter(({ items }) => items.length > 0);

/** What an item table or a random group is called in a list: one without a name by its number. */
export const tableName = ({ name, number }: { name: string; number: number }): string =>
  name || `${number + 1}`;

/** The positions of a random group that a thing can be picked from: an item from those for items, and others from the rest. */
export const positionsFor = ({ positions }: Pick<RandomGroup, "positions">, isItem: boolean) =>
  positions.flatMap((held, at) => ((held === "item") === isItem ? [{ at, held }] : []));

/** A random group with one position and one line, which holds nothing yet. */
export const newGroup = (number: number, name: string): RandomGroup => ({
  number,
  name,
  positions: ["unit"],
  lines: [{ percent: 100, ids: [""] }],
});

type Parts = Pick<RandomGroup, "positions" | "lines">;

/** With one more position, at which no line has anything yet. */
export const withPosition = ({ positions, lines }: Parts): Parts => ({
  positions: [...positions, "unit"],
  lines: lines.map((line) => ({ ...line, ids: [...line.ids, ""] })),
});

export const withoutPosition = ({ positions, lines }: Parts, at: number): Parts => ({
  positions: positions.toSpliced(at, 1),
  lines: lines.map((line) => ({ ...line, ids: line.ids.toSpliced(at, 1) })),
});

/** With a position for something else, which empties it: what was there is of another kind. */
export const holding = ({ positions, lines }: Parts, at: number, held: GroupPosition): Parts => ({
  positions: positions.with(at, held),
  lines: lines.map((line) => ({ ...line, ids: line.ids.with(at, "") })),
});

/** The line to add: what is left of the chances, for nothing. */
export const newLine = ({ positions, lines }: Parts): GroupLine => ({
  percent: Math.max(percentLeft(lines), 0),
  ids: positions.map(() => ""),
});
