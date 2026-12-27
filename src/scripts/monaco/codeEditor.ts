import { createModelReference } from "@codingame/monaco-vscode-api/monaco";
import * as monaco from "@codingame/monaco-vscode-editor-api";
import type { MapLanguage } from "../../bridge/index.ts";
import { typedText } from "../../controls/index.ts";
import { type CodeTheme, currentCodeTheme } from "../../settings/index.ts";
import { setMonacoTheme, startMonaco } from "./setup.ts";

/** A script to show: its id, its text as the map has it, and what it is in. */
export type Script = { id: number; text: string; language: MapLanguage; readOnly: boolean };

/** A document that is there or on its way, and the language that it is in. */
type Opening = { language: MapLanguage; document: Promise<Document> };

type Document = {
  reference: Awaited<ReturnType<typeof createModelReference>>;
  model: monaco.editor.ITextModel;
  typed: ReturnType<typeof typedText>;
  /** Where the user left it. */
  view: monaco.editor.ICodeEditorViewState | null;
};

const endings: Record<MapLanguage, string> = { jass: "j", lua: "lua" };

/** Monaco has all of a text's lines end the same way, and a script of a map can have them end in two. */
const sameEnds = (text: string): string => text.replace(/\r\n?/g, "\n");

/**
 * One Monaco editor with a document for each script, so each keeps its undo, and comes back with its caret and scroll. It
 * lives as long as the page does, and is drawn while it is in an element (`attach`). What is typed is sent as in any box:
 * when the editor loses the focus or goes, or when a save asks.
 */
export class CodeEditor {
  readonly #element: HTMLElement;
  readonly #editor: monaco.editor.IStandaloneCodeEditor;
  readonly #send: (id: number, text: string) => void;
  readonly #documents = new Map<number, Opening>();
  /** Those that close. A new one by the same id is the same file, so it waits until that is gone. */
  readonly #closing = new Map<number, Promise<void>>();
  #shown: Document | null = null;
  // The script asked for last: opening another takes a moment.
  #wanted = -1;
  // The folder that the documents are in. VS Code keeps the undo of a document that is closed for the next one at its path that has
  // the same text, so what is another script gets another folder.
  #folder = 1;
  // True while the map's text goes in, which is not typing.
  #filling = false;

  private constructor(element: HTMLElement, send: (id: number, text: string) => void) {
    this.#element = element;
    this.#send = send;
    this.#editor = monaco.editor.create(element, {
      automaticLayout: true,
      fontFamily: "'JetBrains Mono Variable', ui-monospace, monospace",
      fontSize: 13,
      fontLigatures: true,
      model: null,
      // A line mostly ends in a word, which Enter would make one that the list under it has. Tab takes one.
      acceptSuggestionOnEnter: "off",
      // The app opens no other window.
      links: false,
      // The markers that JASS folds by are its functions and blocks: each would stand in the minimap as a heading.
      minimap: { showRegionSectionHeaders: false },
    });
    this.#editor.onDidBlurEditorText(this.#sendTyped);
    // Replacing changes the text while the box to find something in has the focus.
    this.#editor.onDidBlurEditorWidget(this.#sendTyped);
  }

  /** @param send Sends the text of a script that the user typed in. */
  static async start(send: (id: number, text: string) => void): Promise<CodeEditor> {
    const element = document.createElement("div");
    element.style.height = "100%";
    // The window keeps the keys that it keeps from any box, such as those of a save.
    element.dataset.leavesKeys = "";
    await startMonaco(element, currentCodeTheme());
    return new CodeEditor(element, send);
  }

  readonly #sendTyped = (): void => this.#shown?.typed.send();

  /** Puts it in an element. Returns the function that takes it out. */
  attach(element: HTMLElement): () => void {
    element.append(this.#element);
    // It was measured while it was in no element. With that size the browser would scroll to the caret as it gets the focus.
    this.#editor.layout();
    if (this.#shown) this.#editor.focus();
    return () => {
      this.#sendTyped();
      this.#element.remove();
    };
  }

  wear(theme: CodeTheme): Promise<void> {
    return setMonacoTheme(theme);
  }

  /** Shows a script, with the caret in it, or puts its new text in while it shows. */
  async show({ id, text, language, readOnly }: Script): Promise<void> {
    this.#wanted = id;
    if (this.#documents.get(id)?.language !== language) void this.close(id);
    let opening = this.#documents.get(id);
    if (!opening) {
      opening = { language, document: this.#opened(id, text, language) };
      this.#documents.set(id, opening);
    }
    const script = await opening.document.catch((error) => {
      // The next time it shows it is opened anew.
      if (this.#documents.get(id) === opening) this.#documents.delete(id);
      throw error;
    });
    // Another one is to show by now, or this one was closed.
    if (this.#wanted !== id || this.#documents.get(id) !== opening) return;
    this.#editor.updateOptions({ readOnly });
    if (!script.typed.holds()) this.#fill(script.model, text);
    if (this.#shown === script) return;
    this.#leave();
    this.#shown = script;
    this.#editor.setModel(script.model);
    if (script.view) this.#editor.restoreViewState(script.view);
    this.#editor.focus();
  }

  #leave(): void {
    if (!this.#shown) return;
    this.#sendTyped();
    this.#shown.view = this.#editor.saveViewState();
    this.#shown = null;
  }

  // A document is a file in VS Code's own file system, in memory, held by a reference: VS Code disposes one made any other
  // way, and a language server will want files.
  async #opened(id: number, text: string, language: MapLanguage): Promise<Document> {
    const uri = monaco.Uri.file(`/map-${this.#folder}/script-${id}.${endings[language]}`);
    await this.#closing.get(id);
    const reference = await createModelReference(uri, text);
    const model = reference.object.textEditorModel;
    if (!model) throw new Error(`No document for ${uri.path}`);
    const typed = typedText(
      () => model.getValue(),
      (typed) => this.#send(id, typed),
    );
    model.onDidChangeContent(() => {
      if (!this.#filling) typed.changed();
    });
    return { reference, model, typed, view: null };
  }

  /** Puts the map's text in, after an edit elsewhere or an undo. It is a step of its own for the document's undo. */
  #fill(model: monaco.editor.ITextModel, text: string): void {
    if (sameEnds(model.getValue()) === sameEnds(text)) return;
    this.#filling = true;
    model.pushStackElement();
    model.pushEditOperations([], [{ range: model.getFullModelRange(), text }], () => null);
    model.pushStackElement();
    this.#filling = false;
  }

  /**
   * Closes a script, and sends what was typed in it.
   * @param isGone Whether the map has it no more, so that the next one by its id is another.
   */
  close(id: number, isGone = false): Promise<void> {
    if (isGone) this.#folder++;
    const opening = this.#documents.get(id);
    if (!opening) return this.#closing.get(id) ?? Promise.resolve();
    this.#documents.delete(id);
    const closing = this.#closed(opening).finally(() => {
      if (this.#closing.get(id) === closing) this.#closing.delete(id);
    });
    this.#closing.set(id, closing);
    return closing;
  }

  async #closed({ document }: Opening): Promise<void> {
    const script = await document.catch(() => null);
    if (!script) return;
    script.typed.send();
    if (this.#shown === script) {
      this.#shown = null;
      this.#editor.setModel(null);
    }
    // The text is the map's: nothing of it is to be saved to the file, which would keep the document alive.
    await script.reference.object.revert({ soft: true });
    script.reference.dispose();
  }

  /** Closes all: another map is open. */
  async closeAll(): Promise<void> {
    this.#folder++;
    await Promise.all([...this.#documents.keys()].map((id) => this.close(id)));
  }
}
