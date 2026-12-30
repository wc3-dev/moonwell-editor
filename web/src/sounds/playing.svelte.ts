import { soundRules } from "../bridge/index.ts";
import { type Shell, t } from "../controls/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";
import { Player, type Tuning } from "./player.svelte.ts";

/** Playing what is chosen: a sound of the map's by its values, or a file as it is. */
export class Playing {
  readonly player = new Player();
  readonly #shell: Shell;
  readonly #editor: Pick<SoundEditor, "all" | "files" | "sounds">;
  // The number of the map's sound that plays; null for a file by itself.
  #played = $state.raw<number | null>(null);

  constructor(shell: Shell, editor: Pick<SoundEditor, "all" | "files" | "sounds">) {
    this.#shell = shell;
    this.#editor = editor;
  }

  /** The one that a press of play is for: the first of those chosen. */
  get #next(): { path: string; number: number | null } | null {
    const [path] = this.#editor.files.chosen;
    if (path !== undefined) return { path, number: null };
    const [sound] = this.#editor.sounds;
    return sound ? { path: sound.path, number: sound.number } : null;
  }

  /** Whether there is something to play or to stop. */
  get canPlay(): boolean {
    return this.player.path !== "" || this.#next !== null;
  }

  /** Whether what is chosen plays. */
  get plays(): boolean {
    const next = this.#next;
    return next !== null && this.player.path === next.path && this.#played === next.number;
  }

  /** Plays what is chosen, or stops it when it plays. */
  readonly play = async (): Promise<void> => {
    const next = this.#next;
    if (!next || this.plays) {
      this.player.stop();
      return;
    }
    this.#played = next.number;
    try {
      await this.player.play(
        next.path,
        () => this.#tuning,
        async () => {
          const file = await this.#editor.files.now(next.path);
          return file?.path ?? next.path;
        },
      );
    } catch {
      this.#shell.say(t("sounds.cannotPlay", { path: next.path }), { warn: true });
    }
  };

  /** Stops what plays when it is one of the map's sounds. */
  stopSound(): void {
    if (this.#played !== null) this.player.stop();
  }

  /** How what plays is to sound: a sound as its values say, and a file or music as it is. */
  get #tuning(): Tuning {
    const sound = this.#editor.all?.find(({ number }) => number === this.#played);
    return sound && !sound.music
      ? {
          volume: sound.volume / soundRules.mostVolume,
          pitch: sound.pitch,
          looping: sound.looping,
        }
      : { volume: 1, pitch: 1, looping: false };
  }

  /** Has what plays follow its values, and stop once an undo takes it from the map. For an `$effect`. */
  readonly follow = (): void => {
    const { all } = this.#editor;
    if (all && this.#played !== null && !all.some(({ number }) => number === this.#played)) {
      this.player.stop();
    } else {
      this.player.tune(this.#tuning);
    }
  };
}
