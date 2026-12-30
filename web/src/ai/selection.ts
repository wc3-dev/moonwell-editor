/** What is selected in a list of an AI. A line has no other mark than its place, so an undo or a redo can put another one there. */
export type Selected = {
  /** The list on the stage that the lines are of (`AiEditor.spot`). */
  spot: string;
  /** The places of the lines, in order. */
  lines: readonly number[];
  /** The line that Shift selects from, and the arrows go from. */
  at: number;
  /** The line that was picked last, which the list scrolls to. */
  lead: number;
};

export const nothingSelected: Selected = { spot: "", lines: [], at: 0, lead: 0 };

/** The same lines at their places in the list as it is now. One that is gone is let go. Both lists have a text for each line. */
export function followed(
  selected: Selected,
  before: readonly string[],
  now: readonly string[],
): Selected {
  const placeOf = placesIn(before, now);
  const lines = selected.lines.flatMap((line) => placeOf(line) ?? []).sort((a, b) => a - b);
  const last = lines.at(-1) ?? 0;
  const at = placeOf(selected.at) ?? last;
  return { ...selected, lines, at, lead: placeOf(selected.lead) ?? last };
}

/** Finds where a line of a list is in the next one: by its text where the two differ, and by its place when only that text changed. */
function placesIn(
  before: readonly string[],
  now: readonly string[],
): (line: number) => number | null {
  const most = Math.min(before.length, now.length);
  let start = 0;
  while (start < most && before[start] === now[start]) start++;
  let end = 0;
  while (end < most - start && before.at(-1 - end) === now.at(-1 - end)) end++;

  const found = new Map<number, number>();
  const free = Array.from({ length: now.length - end - start }, (_, by) => start + by);
  const changed: number[] = [];
  for (let line = start; line < before.length - end; line++) {
    const at = free.findIndex((place) => now[place] === before[line]);
    if (at < 0) changed.push(line);
    else found.set(line, free.splice(at, 1)[0] as number);
  }
  if (changed.length === free.length) {
    for (const [by, line] of changed.entries()) found.set(line, free[by] as number);
  }
  return (line) => {
    if (line < start) return line;
    if (line >= before.length - end) return line + now.length - before.length;
    return found.get(line) ?? null;
  };
}
