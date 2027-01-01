/** What was read of a map: a number that no other reading has, and its files that have changed since. */
type Reading = { number: number; changed: readonly string[] };

// The one that shows, and those of the maps that are open, by their numbers (`OpenMap.id`).
let now = $state.raw<Reading>({ number: 0, changed: [] });
let shown = 0;
let last = 0;
const all = new Map<number, Reading>();

function put(map: number, reading: Reading): void {
  shown = map;
  now = reading;
  all.set(map, reading);
}

/**
 * Another text for each map that is open, each time one is read from disk, and after its files were changed. They may be others then at
 * the same paths, and a page keeps the picture it has of an address, so this is a part of a picture's.
 */
export const readings = (): string => `${now.number}.${now.changed.length}`;

/** The same for one file, by the path that object data name it by: another text only when that file may be another. */
export function readingsOf(path: string): string {
  const key = path.toLowerCase();
  return `${now.number}.${now.changed.filter((each) => each.toLowerCase() === key).length}`;
}

/**
 * The files of the open map that have changed since it was read, by the paths that object data name them by, the last at the
 * end: for what keeps more than a picture of them.
 */
export const changedFiles = (): readonly string[] => now.changed;

/** A map was read from disk, which shows now: another one, or the open one again. */
export function mapRead(map: number): void {
  put(map, { number: ++last, changed: [] });
}

/** A map that was read before shows again. */
export function mapShown(map: number): void {
  put(map, all.get(map) ?? now);
}

/** A map is not open any more. */
export function mapClosed(map: number): void {
  all.delete(map);
}

/** Files of the map that shows came, went or have something else in them. */
export function filesChanged(paths: readonly string[]): void {
  put(shown, { ...now, changed: [...now.changed, ...paths] });
}
