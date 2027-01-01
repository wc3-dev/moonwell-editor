/** From how many milliseconds of frames a rate is worked out: a shorter time makes a number that nobody can read. */
const span = 500;

/** How many frames a second are drawn, told anew twice a second. */
export class FrameRate {
  readonly #tell: (rate: number) => void;
  /** When the frame was drawn that it counts from; null before one is. */
  #since: number | null = null;
  #frames = 0;

  constructor(tell: (rate: number) => void) {
    this.#tell = tell;
  }

  /** A frame was drawn. */
  drew(now: number): void {
    if (this.#since === null) {
      this.#since = now;
      return;
    }
    this.#frames++;
    const passed = now - this.#since;
    if (passed < span) return;
    this.#tell(Math.round((this.#frames * 1000) / passed));
    this.#since = now;
    this.#frames = 0;
  }

  /** Counts from the next frame: none was to be drawn for a while. */
  restart(): void {
    this.#since = null;
    this.#frames = 0;
  }
}
