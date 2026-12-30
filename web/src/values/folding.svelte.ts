/** Which of some sections are open: all of them, but for those that start closed, until the user says otherwise. */
export class Folding {
  #open = $state<Record<string, boolean>>({});

  /** @param closed The keys of those that start closed. */
  constructor(closed: readonly string[] = []) {
    for (const key of closed) this.#open[key] = false;
  }

  isOpen(key: string): boolean {
    return this.#open[key] ?? true;
  }

  set(key: string, open: boolean): void {
    this.#open[key] = open;
  }

  openAll(): void {
    this.#open = {};
  }
}
