import { createModelReference } from "@codingame/monaco-vscode-api/monaco";
import * as monaco from "@codingame/monaco-vscode-editor-api";
import type { MapLanguage } from "../../bridge/index.ts";
import { typedText } from "../../controls/index.ts";
import { type CodeTheme, currentCodeTheme } from "../../settings/index.ts";
import { setMonacoTheme, startMonaco } from "./setup.ts";

/** What a script is of, such as the map's triggers. Each has ids of its own. */
export type ScriptOf = "triggers" | "ai";

/** A script to show. */
export type Script = {
  of: ScriptOf;
  id: number | string;
  /** The number of the map that it is in (`OpenMap.id`). */
  map: number;
  /** Its text as the map has it. */
  text: string;
  language: MapLanguage;
  readOnly: boolean;
  /** Sends its text once the user typed in it. */
  send: (text: string) => void;
};

/** A script that is to show, though its text is yet to come. */
export type ToCome = {
  /** The number of the open map. */
  map: number;
  /** Null while nobody knows which one it is, as before the map's scripts are there. */
  id: number | string | null;
};

/** A document that is there or on its way, and the language that it is in. */
type Opening = { language: MapLanguage; document: Promise<Document> };

type Document = {
  key: string;
  of: ScriptOf;
  reference: Awaited<ReturnType<typeof createModelReference>>;
  model: monaco.editor.ITextModel;
  typed: ReturnType<typeof typedText>;
  /** Where the user left it. */
  view: monaco.editor.ICodeEditorViewState | null;
};

const keyOf = (of: ScriptOf, id: number | string): string => `${of}-${id}`;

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
  /** The documents by their scripts (`keyOf`), all of one map. */
  readonly #documents = new Map<string, Opening>();
  /** Those that close. A new one by the same id is the same file, so it waits until that is gone. */
  readonly #closing = new Map<string, Promise<void>>();
  #map = 0;
  #shown: Document | null = null;
  #takesFocus = true;
  // The script asked for last: opening another takes a moment.
  #wanted = "";
  // The folder that the documents are in. VS Code keeps the undo of a document that is closed for the next one at its path that has
  // the same text, so what is another script gets another folder.
  #folder = 0;
  // True while the map's text goes in, which is not typing.
  #filling = false;

  private constructor(element: HTMLElement) {
    this.#element = element;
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
      // At the end of the text the wheel goes on with what is around it, which the trigger page scrolls.
      scrollbar: { alwaysConsumeMouseWheel: false },
      // The markers that JASS folds by are its functions and blocks: each would stand in the minimap as a heading.
      minimap: { showRegionSectionHeaders: false },
    });
    this.#editor.onDidBlurEditorText(this.#sendTyped);
    // Replacing changes the text while the box to find something in has the focus.
    this.#editor.onDidBlurEditorWidget(this.#sendTyped);
  }

  static async start(): Promise<CodeEditor> {
    const element = document.createElement("div");
    element.style.height = "100%";
    // The window keeps the keys that it keeps from any box, such as those of a save.
    element.dataset.leavesKeys = "";
    await startMonaco(element, currentCodeTheme());
    return new CodeEditor(element);
  }

  readonly #sendTyped = (): void => this.#shown?.typed.send();

  /**
   * Puts it in an element. Returns the function that takes it out.
   * @param of What the scripts are of that the element is for. One of another page is not seen there while its own opens.
   * @param takesFocus Whether a script gets the caret as it shows.
   * @param map The open map's id (or null while loading), so a script from a previous map is cleared while the new one loads.
   */
  attach(element: HTMLElement, of: ScriptOf, takesFocus = true, map?: number | null): () => void {
    this.#takesFocus = takesFocus;
    if (this.#shown && (this.#shown.of !== of || (map !== undefined && this.#map !== map))) {
      this.#leave();
      this.#editor.setModel(null);
    }
    element.append(this.#element);
    // It was measured while it was in no element. With that size the browser would scroll to the caret as it gets the focus.
    this.#editor.layout();
    if (this.#shown) this.#focus();
    return () => {
      this.#sendTyped();
      this.#element.remove();
    };
  }

  wear(theme: CodeTheme): Promise<void> {
    return setMonacoTheme(theme);
  }

  #focus(): void {
    if (this.#takesFocus) this.#editor.focus();
  }

  /** Shows a script, or puts its new text in while it shows. The first of another map closes all others. */
  async show(wanted: Script): Promise<void> {
    const { of, id, map, text, language, readOnly } = wanted;
    const key = keyOf(of, id);
    this.#wanted = key;
    if (map !== this.#map) this.#closeAll();
    this.#map = map;
    if (this.#documents.get(key)?.language !== language) void this.#close(key);
    let opening = this.#documents.get(key);
    if (!opening) {
      opening = { language, document: this.#opened(key, wanted) };
      this.#documents.set(key, opening);
    }
    const script = await opening.document.catch((error) => {
      // The next time it shows it is opened anew.
      if (this.#documents.get(key) === opening) this.#documents.delete(key);
      throw error;
    });
    // Another one is to show by now, or this one was closed.
    if (this.#wanted !== key || this.#documents.get(key) !== opening) return;
    this.#editor.updateOptions({ readOnly });
    if (!script.typed.holds()) this.#fill(script.model, text);
    if (this.#shown === script) return;
    this.#leave();
    this.#shown = script;
    this.#editor.setModel(script.model);
    if (script.view) this.#editor.restoreViewState(script.view);
    this.#focus();
  }

  /**
   * Shows no script, while the one to show is not there. That one stays when it shows already, as while its map is read again, and
   * goes when null says that it does not come.
   */
  showNone(of: ScriptOf, awaited: ToCome | null): void {
    const shown = this.#shown;
    const isOfMap = shown?.of === of && awaited?.map === this.#map;
    if (isOfMap && (awaited.id === null || shown.key === keyOf(of, awaited.id))) return;
    this.#wanted = "";
    if (!shown) return;
    this.#leave();
    this.#editor.setModel(null);
  }

  #leave(): void {
    if (!this.#shown) return;
    this.#sendTyped();
    this.#shown.view = this.#editor.saveViewState();
    this.#shown = null;
  }

  // A document is a file in VS Code's own file system, in memory, held by a reference: VS Code disposes one made any other
  // way, and a language server will want files.
  async #opened(key: string, { of, text, language, send }: Script): Promise<Document> {
    const name = key.replaceAll("\\", "/");
    const uri = monaco.Uri.file(`/map-${this.#folder}/${name}.${endings[language]}`);
    await this.#closing.get(key);
    const reference = await createModelReference(uri, text);
    const model = reference.object.textEditorModel;
    if (!model) throw new Error(`No document for ${uri.path}`);
    const typed = typedText(() => model.getValue(), send);
    model.onDidChangeContent(() => {
      if (!this.#filling) typed.changed();
    });
    return { key, of, reference, model, typed, view: null };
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
  close(of: ScriptOf, id: number | string, isGone = false): Promise<void> {
    if (isGone) this.#folder++;
    return this.#close(keyOf(of, id));
  }

  #close(key: string): Promise<void> {
    const opening = this.#documents.get(key);
    if (!opening) return this.#closing.get(key) ?? Promise.resolve();
    this.#documents.delete(key);
    const closing = this.#closed(opening).finally(() => {
      if (this.#closing.get(key) === closing) this.#closing.delete(key);
    });
    this.#closing.set(key, closing);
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

  #closeAll(): void {
    this.#folder++;
    for (const key of [...this.#documents.keys()]) void this.#close(key);
  }
}
