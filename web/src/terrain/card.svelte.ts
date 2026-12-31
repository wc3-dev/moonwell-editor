import type { GraphicsMode } from "../bridge/index.ts";

/** How many milliseconds after one another the card is lost at most for the map to be too much for it. */
const soon = 120_000;

/**
 * Whether the graphics card draws the map. It can be lost: its driver stops, or runs out of memory. Once can be chance, and the map
 * comes back by itself. A second time soon after, it is what Reforged or Definitive Edition ask of it, and would go on so.
 */
export class Card {
  isLost = $state(false);
  /** The graphics mode that was too much for it; null for none. */
  failed = $state.raw<GraphicsMode | null>(null);
  #last = Number.NEGATIVE_INFINITY;

  /**
   * It is lost while it draws in a graphics mode.
   * @returns Whether that is too much for it, and Classic is not.
   */
  lose(mode: GraphicsMode): boolean {
    const now = performance.now();
    const isTooMuch = mode !== "sd" && now - this.#last < soon;
    this.isLost = true;
    // Who chooses the mode again tries it anew.
    this.#last = isTooMuch ? Number.NEGATIVE_INFINITY : now;
    if (isTooMuch) this.failed = mode;
    return isTooMuch;
  }
}
