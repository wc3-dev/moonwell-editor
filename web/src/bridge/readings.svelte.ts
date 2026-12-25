let count = $state(0);

/**
 * How often a map was read from disk. The map's own files may be others after that at the same paths, and a page keeps the
 * picture it has of an address, so this is a part of a picture's.
 */
export const readings = (): number => count;

/** A map was read from disk: another one, or the open one again. */
export function mapRead(): void {
  count++;
}
