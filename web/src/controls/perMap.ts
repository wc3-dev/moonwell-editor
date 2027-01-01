/**
 * What a page keeps of a map as long as that is open, such as what is chosen: also while the campaign that is open beside it shows, as
 * the user comes back to it.
 */
export class PerMap<Kept> {
  readonly #make: () => Kept;
  readonly #kept = new Map<number, Kept>();

  constructor(make: () => Kept) {
    this.#make = make;
  }

  /** That of a map, by its number (`OpenMap.id`), for a `$derived`; a new one that is not kept while none is open. */
  of(map: number | undefined): Kept {
    if (map === undefined) return this.#make();
    const kept = this.#kept.get(map) ?? this.#make();
    // The last two are all that can be open.
    this.#kept.delete(map);
    for (const old of [...this.#kept.keys()].slice(0, -1)) this.#kept.delete(old);
    this.#kept.set(map, kept);
    return kept;
  }
}
