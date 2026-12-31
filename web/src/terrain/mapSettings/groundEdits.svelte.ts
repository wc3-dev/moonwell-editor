import type { SetBoundsArgs, TilesetPlan } from "../../bridge/index.ts";

/**
 * An edit that the user puts together and has not applied yet. It is gone once the map has something else than what it was made from,
 * as after an undo.
 */
export class Waiting<Edit> {
  #kept = $state.raw<{ edit: Edit; from: string } | null>(null);

  /** The edit, for what the map has now; null for none. */
  of(now: unknown): Edit | null {
    const kept = this.#kept;
    return kept?.from === JSON.stringify(now) ? kept.edit : null;
  }

  set(edit: Edit, from: unknown): void {
    this.#kept = { edit, from: JSON.stringify(from) };
  }

  drop(): void {
    this.#kept = null;
  }
}

/**
 * What the user puts together for the map's size and its tileset. It waits until it is applied, also while another part of the settings
 * shows, and goes as their window closes.
 */
export class GroundEdits {
  readonly size = new Waiting<SetBoundsArgs>();
  /** What the width was to the height when the user locked that; null once they unlocked it, and undefined until they do either. */
  locked = $state<number | null>();
  readonly tileset = new Waiting<TilesetPlan>();

  dropSize(): void {
    this.size.drop();
    this.locked = undefined;
  }

  readonly drop = (): void => {
    this.dropSize();
    this.tileset.drop();
  };
}
