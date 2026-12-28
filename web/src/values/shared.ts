/** What all of several things have, such as a value of the sounds that are chosen. Null when they differ, and for no things. */
export function sharedBy<Thing, Value>(
  things: readonly Thing[],
  of: (thing: Thing) => Value,
): Value | null {
  const [first, ...others] = new Set(things.map(of));
  return first === undefined || others.length > 0 ? null : first;
}
