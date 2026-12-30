import { onDestroy } from "svelte";
import { errorText } from "../../bridge/index.ts";
import type { DrawnMap } from "../drawnMap.svelte.ts";

/** The edits a dialog sends, one at a time, and what came of the last. Made with the dialog, as it goes with that. */
export class Asking {
  busy = $state(false);
  /** Why the core refused it; "" when it did not. */
  refused = $state("");
  /** What it did, to say in the dialog; "" for nothing. */
  done = $state("");
  readonly #drawn: Pick<DrawnMap, "caughtUp">;
  /** Whether the dialog was closed. */
  #isGone = false;

  constructor(drawn: Pick<DrawnMap, "caughtUp">) {
    this.#drawn = drawn;
    onDestroy(() => {
      this.#isGone = true;
    });
  }

  /**
   * Sends an edit and waits until the view has it. Gives whether the core took it, for the dialog to close: not when it was closed
   * meanwhile, as another one can be open by then.
   */
  async send<Answer>(
    edit: () => Promise<Answer>,
    says: (answer: Answer) => string = () => "",
  ): Promise<boolean> {
    this.busy = true;
    this.refused = "";
    this.done = "";
    try {
      this.done = says(await edit());
      await this.#drawn.caughtUp();
      return !this.#isGone;
    } catch (error) {
      this.refused = errorText(error);
      return false;
    } finally {
      this.busy = false;
    }
  }
}
