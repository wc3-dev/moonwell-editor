import type { GroupLine, GroupPosition, RandomGroup } from "../../bridge/index.ts";

/** What is left of 100 percent; less than 0 when there is too much. */
export const percentLeft = (chances: readonly { percent: number }[]): number =>
  chances.reduce((left, { percent }) => left - percent, 100);

/** A list with something else in the place of one of it. */
export const withAt = <Value>(
  list: readonly Value[],
  at: number,
  change: Partial<Value>,
): Value[] => list.map((each, index) => (index === at ? { ...each, ...change } : each));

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
