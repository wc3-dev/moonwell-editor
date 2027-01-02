import type { GraphicsMode } from "../bridge/index.ts";

/** How many milliseconds after one another the card is lost at most for the map to be too much for it. */
const soon = 120_000;
/** How many times so for that. In Classic it is the last thing to try, so chance gets one more. */
const isEnough = (mode: GraphicsMode, times: number) => times >= (mode === "sd" ? 3 : 2);

/**
 * Whether the graphics card draws the map. It can be lost: its driver stops, or runs out of memory. Once can be chance, and the map
 * comes back by itself. A second time soon after, it is what Reforged or Definitive Edition ask of it, and would go on so. When Classic
 * is too much for it as well, the map is not drawn until the user has it try again.
 */
export class Card {
  isLost = $state(false);
  /** The graphics mode that was too much for it; null for none. */
  failed = $state.raw<GraphicsMode | null>(null);
  /** How many times it was lost in a mode, each soon after the one before, and when the last was. */
  #lost: { mode: GraphicsMode; times: number; last: number } | null = null;

  /**
   * It is lost while it draws in a graphics mode.
   * @returns Whether that is too much for it.
   */
  lose(mode: GraphicsMode): boolean {
    const before = this.#lost;
    const last = performance.now();
    const isSoon = before?.mode === mode && last - before.last < soon;
    const times = isSoon ? before.times + 1 : 1;
    const isTooMuch = isEnough(mode, times);
    this.isLost = true;
    if (isTooMuch) this.failed = mode;
    // Who chooses the mode again tries it anew.
    this.#lost = isTooMuch ? null : { mode, times, last };
    return isTooMuch;
  }
}
