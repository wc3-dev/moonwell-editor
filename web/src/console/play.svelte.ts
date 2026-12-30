import { errorText, on, part } from "../bridge/index.ts";
import { allMade, type Shell, sendTyped, t } from "../controls/index.ts";

const messages = part("play");

/** A line of what came of playing the map. */
export type PlayLine = { key: number; time: string; text: string; warn: boolean };

/** How many lines are kept. */
const most = 200;

/** Playing the open map in the game, and what came of it. The game gets a copy with the edits that are not saved. */
export class Play {
  /** Whether a game runs that the editor started. */
  running = $state(false);
  /** Whether the map is on its way to the game. */
  starting = $state(false);
  lines = $state.raw<readonly PlayLine[]>([]);
  readonly #shell: Pick<Shell, "beforeSave" | "map" | "opening" | "say">;
  #count = 0;

  constructor(shell: Pick<Shell, "beforeSave" | "map" | "opening" | "say">) {
    this.#shell = shell;
    let told = false;
    on("play", "changed", ({ running, code }) => {
      told = true;
      this.running = running;
      if (running || this.starting) return;
      // Null for one that the editor ended.
      if (code) this.#tell(t("play.crashed", { code }), true);
      else this.#add(t("play.ended"));
    });
    // One that was started before the page was loaded again. What the core tells before it answers is news to that. When it cannot be
    // asked, the window says so.
    messages.state().then(
      ({ running }) => {
        if (!told) this.running = running;
      },
      () => {},
    );
  }

  /** Plays the map as it is now, in place of a game that runs already. */
  readonly start = async (): Promise<void> => {
    const { map } = this.#shell;
    if (this.starting || !map) return;
    sendTyped();
    this.starting = true;
    try {
      await allMade();
      await this.#shell.beforeSave();
      // The user has opened another map meanwhile, which they did not ask to play.
      if (this.#shell.map?.id !== map.id || this.#shell.opening) return;
      const { note } = await messages.start();
      this.#tell(t("play.started", { map: this.#shell.map.info.name }));
      for (const line of note.split("\n").filter(Boolean)) this.#add(line, true);
    } catch (error) {
      this.#tell(errorText(error), true);
    } finally {
      this.starting = false;
    }
  };

  /** Ends the game. */
  readonly stop = async (): Promise<void> => {
    await messages.stop();
  };

  #tell(text: string, warn = false): void {
    this.#add(text, warn);
    this.#shell.say(text, { warn });
  }

  #add(text: string, warn = false): void {
    const time = new Date().toLocaleTimeString([], { timeStyle: "medium" });
    this.lines = [...this.lines.slice(1 - most), { key: ++this.#count, time, text, warn }];
  }
}
