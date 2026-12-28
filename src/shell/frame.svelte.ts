import { type About, on, part, settingsRules, type WindowState } from "../bridge/index.ts";
import { type Theme, themeVariables } from "../settings/index.ts";

const nextFrame = () => new Promise(requestAnimationFrame);

/** What the window is asked fails only when the page has lost the core, which it says elsewhere. */
const quietly = (asked: Promise<unknown>): void => {
  asked.catch(() => {});
};

/** The window around the page. In a browser there is none: `state` is null, and nothing is asked of it. */
export class Frame {
  readonly #messages = part("window");
  state = $state.raw<WindowState | null>(null);
  /** The program's version, and those of what it runs on; null until the core has said. */
  about = $state.raw<About | null>(null);
  readonly #there = $derived(this.state !== null);
  #closing = false;

  /** @param mayClose Settles the edits that are not saved. False when the window is to stay open. */
  constructor(mayClose: () => Promise<boolean>) {
    on("window", "changed", (state) => {
      this.state = state;
    });
    on("window", "closing", () => void this.#close(mayClose));
  }

  async start(): Promise<void> {
    [this.state, this.about] = await Promise.all([this.#messages.state(), this.#messages.about()]);
  }

  /** Has the window show the page once it has painted, fonts and all. The window shows only its colour until then. */
  async appear(): Promise<void> {
    if (!this.#there) return;
    // The first frame finds out which fonts the page needs. A frame is on the screen when the one after it begins.
    await nextFrame();
    await document.fonts?.ready;
    await nextFrame();
    await nextFrame();
    quietly(this.#messages.painted());
  }

  minimize = (): void => quietly(this.#messages.minimize());
  /** Fills the screen, or not any more. */
  maximize = (): void => quietly(this.#messages.maximize());
  close = (): void => quietly(this.#messages.close());
  /** Opens the folder of the log of errors. */
  showLog = (): Promise<unknown> => this.#messages.showLog();

  /** Makes the whole page as large as the settings say, in percent. */
  scale(percent: number): void {
    if (this.#there) quietly(this.#messages.scale({ percent }));
  }

  /** Has the page's theme on the window too. */
  wear(theme: Theme): void {
    if (!this.#there) return;
    const colors = themeVariables(theme);
    quietly(
      this.#messages.colors({
        gutter: colors[settingsRules.gutterVariable] ?? "",
        border: colors[settingsRules.borderVariable] ?? "",
      }),
    );
  }

  /** The user wants to close the window, which waits for the page to say that it may. */
  async #close(mayClose: () => Promise<boolean>): Promise<void> {
    // At once: a page that does not answer is taken for gone.
    const held = this.#messages.hold().catch(() => true);
    if (this.#closing) return;
    this.#closing = true;
    try {
      // Too late, the window has asked the user itself.
      if (!(await held)) return;
      if (await mayClose()) await this.#messages.closeNow();
    } finally {
      this.#closing = false;
    }
  }
}
