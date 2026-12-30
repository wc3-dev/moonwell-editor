import { untrack } from "svelte";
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
  /** Whether to take files out of the map, and what names them and finds none then, or finds another file still. */
  | { about: "remove"; files: ImportedFile[]; uses: FileUse[]; findsAnother: boolean }
  /** Which files something was not done with. */
  | { about: "left"; title: string; left: readonly LeftImport[] }
  /** What names files still by the paths they had. */
  | { about: "behind"; uses: readonly FileUse[] };

/** How the page asks for a path. */
type PathQuestion = Pick<Extract<Question, { about: "path" }>, "title" | "action" | "hint">;

/** What the page asks the user or says, one thing at a time. What comes meanwhile waits until that one is closed. */
export class Questions {
  readonly #shell: Shell;
  #open = $state.raw<readonly { map: number; of: Question }[]>([]);

  constructor(shell: Shell) {
    this.#shell = shell;
    // What was asked of a map waits no longer once another one is open.
    $effect.root(() => {
      $effect(() => {
        const map = this.#map;
        untrack(() => {
          const gone = this.#open.filter((each) => each.map !== map);
          if (gone.length === 0) return;
          this.#open = this.#open.filter((each) => each.map === map);
          for (const { of } of gone) giveUp(of);
        });
      });
    });
  }

  get #map(): number {
    return this.#shell.map?.id ?? 0;
  }

  /** What it asks or says now; null for nothing. Another map has none. */
  get now(): Question | null {
    return this.#open.find(({ map }) => map === this.#map)?.of ?? null;
  }

  ask(of: Question): void {
    // A key pressed twice before the dialog is there asks for the same twice.
    const again = ["remove", "path"].includes(of.about)
      ? this.#open.filter((each) => each.of.about === of.about)
      : [];
    this.#open = [...this.#open.filter((each) => !again.includes(each)), { map: this.#map, of }];
    for (const each of again) giveUp(each.of);
  }

  #done(question: Question | null): void {
    this.#open = this.#open.filter(({ of }) => of !== question);
  }

  /** Closes the one that shows. The user gave up what it asks. */
  readonly close = (): void => {
    const { now } = this;
    this.#done(now);
    if (now) giveUp(now);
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
      const asked: Question = question((answer) => {
        this.#done(asked);
        resolve(answer);
      });
      this.ask(asked);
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

/** Tells what asked that the user gave no answer. */
function giveUp(question: Question): void {
  if (question.about === "taken" || question.about === "path") question.answer(null);
}
