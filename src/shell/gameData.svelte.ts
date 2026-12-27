import { errorText, type GameDataState, inSystemDialog, on, part } from "../bridge/index.ts";
import { settings } from "../settings/index.ts";

/** What there is to say about the game's data. */
export type GameDataView = "missing" | "loading" | "failed" | "ready";

/** The folder that was asked for last. */
const wantedOf = ({ folder, next }: GameDataState): string | null => next ?? folder;

/** Whether the data of that folder are on their way. */
const isLoading = ({ loaded, next, error }: GameDataState): boolean =>
  error === null && (!loaded || next !== null);

/**
 * The game's standard data, which the core loads in the background. No map can be opened before it is there. While another folder
 * loads, and when that one fails, the data that was there stays in use.
 */
export class GameData {
  readonly #messages = part("gameData");
  /** Where it stands; null until the core has said. */
  state = $state.raw<GameDataState | null>(null);
  /** Why no folder could be chosen; "" when one could. */
  problem = $state("");

  readonly view: GameDataView | null = $derived.by(() => {
    if (!this.state) return null;
    if (this.state.loaded) return "ready";
    if (this.state.error !== null) return "failed";
    return this.state.folder === null ? "missing" : "loading";
  });

  /** Ends once the data is there. */
  readonly ready: Promise<void>;
  #setReady = () => {};
  // The folder the user chose, until it has loaded.
  #chosen: string | null = null;

  /** @param failed Called when another folder has no data to take the place of that in use. */
  constructor(failed: (folder: string, error: string) => void = () => {}) {
    this.ready = new Promise((resolve) => {
      this.#setReady = resolve;
    });
    on("gameData", "changed", (state) => {
      this.#take(state);
      if (state.next !== null && state.error !== null) failed(state.next, state.error);
    });
  }

  /** Asks where it stands, for a page that was loaded after the core told. */
  async start(): Promise<void> {
    this.#take(await this.#messages.state());
  }

  /** Lets the user choose the game's folder. It is in the settings once it has loaded: a wrong one replaces none. */
  choose = async (): Promise<void> => {
    this.problem = "";
    const before = this.state;
    const loads = before !== null && isLoading(before);
    try {
      const state = await inSystemDialog(() => this.#messages.choose());
      if (!state) return;
      // When the user chooses none, everything is as it was, but that what was loading by then can be over.
      const isNew = loads
        ? wantedOf(state) !== wantedOf(before)
        : state.version !== before?.version;
      if (isNew) this.#chosen = wantedOf(state);
      this.#take(state);
      // It can have loaded before that answer came.
      this.#keepChosen();
    } catch (error) {
      this.problem = errorText(error);
    }
  };

  // An answer can come after what the core has told since.
  #take(state: GameDataState): void {
    if (this.state && state.version < this.state.version) return;
    this.state = state;
    if (!state.loaded) return;
    this.#keepChosen();
    this.#setReady();
  }

  /** Puts the folder the user chose in the settings, if it has loaded. */
  #keepChosen(): void {
    const { state } = this;
    if (!state?.loaded || state.next !== null) return;
    if (state.folder !== null && state.folder === this.#chosen) settings.gameFolder = state.folder;
    this.#chosen = null;
  }
}
