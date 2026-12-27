let count = $state(0);
let changed = $state.raw<readonly string[]>([]);
let maps = $state(0);

/**
 * How often a map was read from disk, or files of the open one were changed. They may be others after that at the same paths,
 * and a page keeps the picture it has of an address, so this is a part of a picture's.
 */
export const readings = (): number => count;

/** The same for one file, by the path that object data name it by: another text only when that file may be another. */
export function readingsOf(path: string): string {
  const key = path.toLowerCase();
  return `${maps}.${changed.filter((each) => each.toLowerCase() === key).length}`;
}

/**
 * The files of the open map that have changed since it was read, by the paths that object data name them by, the last at the
 * end: for what keeps more than a picture of them.
 */
export const changedFiles = (): readonly string[] => changed;

/** A map was read from disk: another one, or the open one again. */
export function mapRead(): void {
  count++;
  maps++;
  changed = [];
}

/** Files of the open map came, went or have something else in them. */
export function filesChanged(paths: readonly string[]): void {
  count++;
  changed = [...changed, ...paths];
}
