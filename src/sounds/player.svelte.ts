import { bytes } from "../bridge/index.ts";

/** How a sound is played. */
export type Tuning = {
  /** How loud, from 0 to 1. */
  volume: number;
  /** How high; 1 is as recorded. The game plays a higher sound faster too. */
  pitch: number;
  looping: boolean;
};

/** Plays one sound at a time, of the map's files and the game's. */
export class Player {
  /** The path of the file that plays; "" for none. */
  path = $state("");
  /** How much of it has played, from 0 to 1. */
  done = $state(0);
  #audio: HTMLAudioElement | null = null;
  // Another one may be asked for before a file is there.
  #turn = 0;

  /**
   * Plays a file, in place of what plays now. It throws what is wrong with it.
   * @param tuning Gives how it is to sound, once the file is there: that can be another way than when it was asked for.
   * @param find Finds where the file is, which can be under another name.
   */
  async play(path: string, tuning: () => Tuning, find = async () => path): Promise<void> {
    this.stop();
    const turn = this.#turn;
    this.path = path;
    try {
      const from = await find();
      if (turn !== this.#turn) return;
      // The game itself plays Definitive Edition's.
      const file = await bytes("assets", "file", { path: from, mode: "de" });
      if (turn !== this.#turn) return;
      const audio = new Audio(URL.createObjectURL(new Blob([file])));
      this.#audio = audio;
      audio.preservesPitch = false;
      audio.onended = this.stop;
      audio.ontimeupdate = () => {
        this.done = audio.duration > 0 ? audio.currentTime / audio.duration : 0;
      };
      this.tune(tuning());
      await audio.play();
    } catch (error) {
      // One that was stopped as it was about to start is no fault.
      if (turn !== this.#turn) return;
      this.stop();
      throw error;
    }
  }

  /** Has what plays sound otherwise from now on. */
  tune({ volume, pitch, looping }: Tuning): void {
    if (!this.#audio) return;
    this.#audio.volume = volume;
    this.#audio.playbackRate = pitch;
    this.#audio.loop = looping;
  }

  readonly stop = (): void => {
    this.#turn++;
    this.path = "";
    this.done = 0;
    if (!this.#audio) return;
    // The browser tells once more where one is that was paused, and `done` is the next one's by then.
    this.#audio.ontimeupdate = this.#audio.onended = null;
    this.#audio.pause();
    URL.revokeObjectURL(this.#audio.src);
    this.#audio = null;
  };
}
