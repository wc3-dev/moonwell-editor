import { onDestroy } from "svelte";
import { errorText } from "../../bridge/index.ts";
import type { DrawnMap } from "../drawnMap.svelte.ts";

/** The edits that a dialog or a part of the settings sends, one at a time, and what came of the last. Made with that, as it goes with it. */
export class Asking {
  busy = $state(false);
  /** Why the core refused it; "" when it did not. */
  refused = $state("");
  /** What it did, to say there; "" for nothing. */
  done = $state("");
  readonly #drawn: Pick<DrawnMap, "caughtUp">;
  /** Whether it was closed. */
  #isGone = false;

  constructor(drawn: Pick<DrawnMap, "caughtUp">) {
    this.#drawn = drawn;
    onDestroy(() => {
      this.#isGone = true;
    });
  }

  /**
   * Sends an edit and waits until the view has it. Gives whether the core took it, and so whether what waited to be applied is done
   * with: not when it was closed meanwhile, as something else can wait by then.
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
