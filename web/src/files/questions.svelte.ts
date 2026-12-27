import { type FileUse, type ImportedFile, isRefusal, type LeftImport } from "../bridge/index.ts";
import { type Shell, sayWhy } from "../controls/index.ts";

/** What the page asks the user, or has to say and leaves until it is read. */
export type Question =
  /** For a path, where the core has no window to ask in. */
  | {
      about: "path";
      title: string;
      action: string;
      hint: string;
      answer: (path: string | null) => void;
    }
  /** What to do with the files that the map has already. */
  | { about: "taken"; paths: string[]; answer: (replace: boolean | null) => void }
  /** Whether to take files out of the map, and what names them. */
  | { about: "remove"; files: ImportedFile[]; uses: FileUse[] }
  /** Which files something was not done with. */
  | { about: "left"; title: string; left: readonly LeftImport[] }
  /** What names files still by the paths they had. */
  | { about: "behind"; uses: readonly FileUse[] };

/** How the page asks for a path. */
type PathQuestion = Pick<Extract<Question, { about: "path" }>, "title" | "action" | "hint">;

/** What the page asks the user or says, one thing at a time. */
export class Questions {
  readonly #shell: Shell;
  #open = $state.raw<{ map: string; of: Question } | null>(null);

  constructor(shell: Shell) {
    this.#shell = shell;
  }

  get #map(): string {
    return this.#shell.map?.info.path ?? "";
  }

  /** What it asks or says now; null for nothing. Another map has none. */
  get now(): Question | null {
    return this.#open?.map === this.#map ? this.#open.of : null;
  }

  ask(of: Question): void {
    this.#open = { map: this.#map, of };
  }

  readonly close = (): void => {
    const { now } = this;
    this.#open = null;
    if (now?.about === "taken" || now?.about === "path") now.answer(null);
  };

  /** Asks whether files take the place of those that the map has at some paths; null when the user gave up. */
  askTaken(paths: string[]): Promise<boolean | null> {
    return this.#answered((answer) => ({ about: "taken", paths, answer }));
  }

  /** Asks something, and gives the answer; null when the user gave up. */
  #answered<Answer>(
    question: (answer: (answer: Answer | null) => void) => Question,
  ): Promise<Answer | null> {
    return new Promise((resolve) => {
      this.ask(
        question((answer) => {
          this.#open = null;
          resolve(answer);
        }),
      );
    });
  }

  /**
   * Does something with a path that the core asks for (null), or the page where the core has no window. It gives `none` when that
   * did not work, or the user gave up.
   */
  async withPath<Result>(
    question: PathQuestion,
    go: (path: string | null) => Promise<Result>,
    none: Result,
  ): Promise<Result> {
    try {
      try {
        return await go(null);
      } catch (error) {
        if (!isRefusal(error, "noDialogs")) throw error;
      }
      const path = await this.#answered<string>((answer) => ({
        about: "path",
        ...question,
        answer,
      }));
      return path === null ? none : await go(path);
    } catch (error) {
      sayWhy(this.#shell, error);
      return none;
    }
  }
}
