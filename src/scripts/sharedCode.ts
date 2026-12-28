import type { CodeEditor } from "./monaco/codeEditor.ts";

/** Monaco, which a page can start only once: every page that shows scripts shows them in this one. */
export class SharedCode {
  // Started by the first script that shows: it is large, and most maps never ask for it. One that did not start is null again, for
  // the next script to try.
  #code: Promise<CodeEditor> | null = null;

  start(): Promise<CodeEditor> {
    this.#code ??= this.#started();
    return this.#code;
  }

  /** Has Monaco do something, if it was started. Why it did not start is said where it is to show. */
  ifStarted(act: (code: CodeEditor) => unknown): void {
    this.#code?.then(act).catch(() => {});
  }

  async #started(): Promise<CodeEditor> {
    try {
      const { CodeEditor } = await import("./monaco/codeEditor.ts");
      return await CodeEditor.start();
    } catch (error) {
      this.#code = null;
      throw error;
    }
  }
}
