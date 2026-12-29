/** The keys held in a click. */
export type Held = { ctrlKey?: boolean; shiftKey?: boolean };

/**
 * What of a list is chosen after a click on one of it: that one alone. With Ctrl it comes to what is chosen already, or goes from
 * it. With Shift all are, from the one picked last to this one.
 */
export function clicked<Key>(
  list: readonly Key[],
  chosen: readonly Key[],
  last: Key | null,
  key: Key,
  { ctrlKey, shiftKey }: Held = {},
): Key[] {
  const from = last === null ? -1 : list.indexOf(last);
  if (shiftKey && from >= 0) {
    const to = list.indexOf(key);
    if (to < 0) return [key];
    return list.slice(Math.min(from, to), Math.max(from, to) + 1);
  }
  if (!ctrlKey) return [key];
  return chosen.includes(key) ? chosen.filter((each) => each !== key) : [...chosen, key];
}
