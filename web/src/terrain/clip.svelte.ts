import type { ClipView } from "../bridge/index.ts";

/** What was copied, while it is being pasted: it follows the mouse until a click puts it down. */
export class Clip {
  /** What follows the mouse; null when nothing does. */
  pasted = $state.raw<ClipView | null>(null);

  get pasting(): boolean {
    return this.pasted !== null;
  }

  stop(): void {
    this.pasted = null;
  }
}
