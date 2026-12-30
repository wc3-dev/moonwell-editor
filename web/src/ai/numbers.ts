/**
 * Tells which AI is which. The core names one by its path, which changes: with an edit, an undo, or on the page of the files. So the
 * page gives each a number, which it keeps.
 */
export class AiNumbers {
  /** The number that each path had last, also of an AI that is gone: an undo can bring it back. */
  readonly #known = new Map<string, number>();
  #paths: readonly string[] = [];
  #count = 0;
  #first: number | null = null;

  /** The one that was first in the list when that was first there, and has not gone since; null before. */
  get first(): number | null {
    return this.#first;
  }

  of(path: string): number {
    const known = this.#known.get(path);
    if (known !== undefined) return known;
    this.#known.set(path, ++this.#count);
    return this.#count;
  }

  /** Takes the paths that the AIs have now. When one is gone and one is new, that is the same AI. */
  follow(paths: readonly string[]): void {
    const [gone, ...othersGone] = this.#paths.filter((path) => !paths.includes(path));
    const [added, ...othersAdded] = paths.filter((path) => !this.#paths.includes(path));
    const isOne = othersGone.length === 0 && othersAdded.length === 0;
    if (gone !== undefined && added !== undefined && isOne) {
      this.#known.set(added, this.of(gone));
      this.#known.delete(gone);
    }
    this.#paths = paths;
    const numbers = paths.map((path) => this.of(path));
    if (this.#first === null || !numbers.includes(this.#first)) this.#first = numbers[0] ?? null;
  }
}
