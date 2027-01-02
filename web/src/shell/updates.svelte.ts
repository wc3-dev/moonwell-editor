import { type NewVersion, on, part } from "../bridge/index.ts";
import { settings } from "../settings/index.ts";

/** Whether there is a newer version of the editor. The core asks GitHub, and nobody hears of it when that goes wrong. */
export class Updates {
  readonly #messages = part("updates");
  #found = $state.raw<NewVersion | null>(null);

  constructor() {
    on("updates", "found", (version) => {
      this.#found = version;
    });
  }

  /** The newer version, until the user has dismissed it; null for none. */
  get newer(): NewVersion | null {
    return settings.checkForUpdates ? this.#found : null;
  }

  /** Takes what is known, and has the core ask for what is not. */
  async look(): Promise<void> {
    const known = await this.#messages.look().catch(() => null);
    this.#found ??= known;
  }

  /** Has this version never show again. */
  dismiss = (): void => {
    const version = this.#found?.version;
    this.#found = null;
    if (version) this.#messages.dismiss({ version }).catch(() => {});
  };
}
