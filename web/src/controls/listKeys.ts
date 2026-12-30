/** A key pressed in a list or a tree. */
type Press = Pick<KeyboardEvent, "key" | "altKey" | "ctrlKey">;

/** What the keys go through: how many lines there are, and which one the user is at. */
type Lines = {
  /** The index of that one; below 0 for none. */
  at: number;
  count: number;
  /** How many lines fit in view, for Page Up and Page Down; without it those are no keys of the list. */
  page?: number;
  /** For things side by side: how many there are in a row. Left and Right go to the one beside then. */
  columns?: number;
  /** Whether the list belongs to a text box, which has its own use for Home and End. */
  underBox?: boolean;
  /** Whether a line is passed, such as a heading between those that can be picked. */
  passes?: (index: number) => boolean;
};

/**
 * Which line a key goes to, by its index: the one the user is at still when there is none further on, and the first from none. Null
 * for a key that is none of a list's, as one with Alt or Ctrl is.
 */
export function goByKey({ key, altKey, ctrlKey }: Press, lines: Lines): number | null {
  if (altKey || ctrlKey) return null;
  const { at, count, page, columns, underBox, passes = () => false } = lines;
  const last = count - 1;
  const by = {
    ArrowUp: -(columns ?? 1),
    ArrowDown: columns ?? 1,
    ArrowLeft: columns && -1,
    ArrowRight: columns && 1,
    PageUp: page && -page,
    PageDown: page,
  }[key];
  const end = underBox ? undefined : { Home: 0, End: last }[key];
  if (by === undefined && end === undefined) return null;
  if (columns && at >= 0 && isOutmost(key, at, last, columns)) return at;
  let to = end ?? (at < 0 ? 0 : Math.min(Math.max(at + (by ?? 0), 0), last));
  const goesUp = key === "End" || (at >= 0 && (by ?? 0) < 0);
  while (to >= 0 && to <= last && passes(to)) to += goesUp ? -1 : 1;
  return to >= 0 && to <= last ? to : at;
}

/** Whether there is no row above or below the one that the user is in, for Up or Down: the ends of the list are in other columns. */
function isOutmost(key: string, at: number, last: number, columns: number): boolean {
  const row = Math.floor(at / columns);
  return (
    (key === "ArrowUp" && row === 0) || (key === "ArrowDown" && row === Math.floor(last / columns))
  );
}

/** Whether a key opens the line of a tree that the user is at, as Right does, or closes it, as Left does. Null for another key. */
export function foldByKey({ key, altKey, ctrlKey }: Press): boolean | null {
  if (altKey || ctrlKey) return null;
  return { ArrowLeft: false, ArrowRight: true }[key] ?? null;
}
