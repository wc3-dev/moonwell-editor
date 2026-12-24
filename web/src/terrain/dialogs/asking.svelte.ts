import { errorText } from "../../bridge/index.ts";
import type { DrawnMap } from "../drawnMap.svelte.ts";

/** The edits a dialog sends, one at a time, and what came of the last. */
export class Asking {
  busy = $state(false);
  /** Why the core refused it; "" when it did not. */
  refused = $state("");
  /** What it did, to say in the dialog; "" for nothing. */
  done = $state("");
  readonly #drawn: Pick<DrawnMap, "caughtUp">;

  constructor(drawn: Pick<DrawnMap, "caughtUp">) {
    this.#drawn = drawn;
  }

  /** Sends an edit and waits until the view has it. Gives whether the core took it. */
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
      return true;
    } catch (error) {
      this.refused = errorText(error);
      return false;
    } finally {
      this.busy = false;
    }
  }
}
