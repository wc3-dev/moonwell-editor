/** Takes the bytes of a file, which are gone once it returns. */
export type Use<T> = (bytes: Uint8Array<ArrayBuffer>) => T;

/** When a file is read. */
export type When = {
  /** Once this is given, it is not read any more. */
  signal?: AbortSignal | undefined;
  /** Before all the others that wait, or only while none of those is waited for, and then a few at a time. */
  turn?: "first" | "later" | undefined;
};

/** Where files of the app's are in the memory it shares: the number of each, where it begins and how long it is, -1 for none. */
type Places = readonly (readonly [number: number, at: number, length: number])[];

/** What WebView2 gives for it. */
export type SharingView = {
  postMessage(ask: { files: [number: number, address: string][] }): void;
  addEventListener(
    type: "sharedbufferreceived",
    listener: (event: { getBuffer(): ArrayBuffer; additionalData: unknown }) => void,
  ): void;
  releaseBuffer(buffer: ArrayBuffer): void;
};

type Turn = NonNullable<When["turn"]> | "next";

type Asked = {
  address: string;
  turn: Turn;
  signal: AbortSignal | undefined;
  give(bytes: Uint8Array<ArrayBuffer> | null): void;
  drop(reason: unknown): void;
};

/** How many files are asked for at once: enough to keep every core of the computer at it, and few enough to change one's mind. */
const most = { first: 96, next: 96, later: 12 };

/** For how long nothing else must have been waited for before those for later are asked for: one file often names the next. */
const calm = 250;

/**
 * The core's files, in memory that the app shares with the page: the app puts many there at once and says where each is. They
 * come in about the order they were asked for.
 */
export class SharedFiles {
  readonly #view: SharingView;
  /** Those that wait to be asked for. */
  readonly #waiting: Record<Turn, Asked[]> = { first: [], next: [], later: [] };
  readonly #asked = new Map<number, Asked>();
  /** How many of those asked for are not for later, and when the last of them came. */
  #urgent = 0;
  #urgentUntil = Number.NEGATIVE_INFINITY;
  #sends = false;
  /** Waits for the calm; null while nothing does. */
  #calm: ReturnType<typeof setTimeout> | null = null;
  // The app's answers to a page before this one may still come here: their numbers are others.
  #last = Math.trunc(Math.random() * 2 ** 40);

  constructor(view: SharingView) {
    this.#view = view;
    view.addEventListener("sharedbufferreceived", (event) => {
      const buffer = event.getBuffer();
      let urgent = false;
      for (const [number, at, length] of event.additionalData as Places) {
        const asked = this.#asked.get(number);
        if (!asked) continue;
        this.#asked.delete(number);
        if (asked.turn !== "later") {
          this.#urgent--;
          urgent = true;
        }
        asked.give(length < 0 ? null : new Uint8Array(buffer, at, length));
      }
      view.releaseBuffer(buffer);
      if (urgent) this.#urgentUntil = performance.now();
      this.#send();
    });
  }

  /** What `use` makes of the bytes of the file at an address; null for no such file. Once the signal is given it fails. */
  read<T>(address: string, use: Use<T>, { signal, turn: asked }: When = {}): Promise<T | null> {
    const turn = asked ?? "next";
    return new Promise((resolve, reject) => {
      const give = (bytes: Uint8Array<ArrayBuffer> | null) => {
        try {
          signal?.throwIfAborted();
          resolve(bytes && use(bytes));
        } catch (error) {
          reject(error);
        }
      };
      this.#waiting[turn].push({ address, turn, signal, give, drop: reject });
      if (this.#sends) return;
      this.#sends = true;
      // All that is asked for in one go is one message.
      queueMicrotask(() => {
        this.#sends = false;
        this.#send();
      });
    });
  }

  #send(): void {
    const files = [...this.#take("first"), ...this.#take("next")];
    if (this.#urgent === 0 && this.#waiting.later.length > 0) {
      const wait = this.#urgentUntil + calm - performance.now();
      if (wait <= 0) files.push(...this.#take("later"));
      else
        this.#calm ??= setTimeout(() => {
          this.#calm = null;
          this.#send();
        }, wait);
    }
    if (files.length > 0) this.#view.postMessage({ files });
  }

  // Those of a turn that are asked for now.
  #take(turn: Turn): [number, string][] {
    const waiting = this.#waiting[turn];
    const files: [number, string][] = [];
    let at = 0;
    for (; at < waiting.length && this.#asked.size < most[turn]; at++) {
      const asked = waiting[at] as Asked;
      if (asked.signal?.aborted) {
        asked.drop(asked.signal.reason);
        continue;
      }
      this.#asked.set(++this.#last, asked);
      if (turn !== "later") this.#urgent++;
      files.push([this.#last, asked.address]);
    }
    waiting.splice(0, at);
    return files;
  }
}
