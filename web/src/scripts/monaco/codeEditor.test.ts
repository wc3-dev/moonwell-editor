// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { useFolder } from "../../settings/testing.ts";
import { CodeEditor, type Script } from "./codeEditor.ts";

/** A text in Monaco's file system, which has all its lines end as the first does. */
class Model {
  readonly edits: string[] = [];
  readonly #changed: (() => void)[] = [];
  #text = "";
  isGone = false;
  constructor(text: string) {
    this.set(text);
  }
  set(text: string): void {
    this.#text = text.replace(/\r\n?|\n/g, "\r\n");
  }
  getValue = () => this.#text;
  getFullModelRange = () => null;
  onDidChangeContent = (changed: () => void) => this.#changed.push(changed);
  pushEditOperations = (_: unknown, [{ text }]: [{ text: string }]) => {
    this.edits.push(text);
    this.set(text);
    for (const changed of this.#changed) changed();
  };
}

const monaco = vi.hoisted(() => ({
  /** The files, each with how many hold it. */
  files: new Map<string, { model: unknown; held: number }>(),
  made: [] as unknown[],
  shown: [] as unknown[],
  opens: async () => {},
  reverts: async () => {},
}));

vi.mock("./setup.ts", () => ({ startMonaco: async () => {}, setMonacoTheme: async () => {} }));
vi.mock("@codingame/monaco-vscode-editor-api", () => ({
  Uri: { file: (path: string) => ({ path }) },
  editor: {
    create: () => ({
      onDidBlurEditorText: () => {},
      updateOptions: () => {},
      setModel: (model: unknown) => monaco.shown.push(model),
      saveViewState: () => null,
      restoreViewState: () => {},
      focus: () => {},
    }),
  },
}));
vi.mock("@codingame/monaco-vscode-api/monaco", () => ({
  createModelReference: async ({ path }: { path: string }, text: string) => {
    await monaco.opens();
    const there = monaco.files.get(path);
    const file = there ?? { model: new Model(text), held: 0 };
    if (!there) monaco.made.push(file.model);
    file.held++;
    monaco.files.set(path, file);
    return {
      object: { textEditorModel: file.model, revert: () => monaco.reverts() },
      dispose: () => {
        file.held--;
        if (file.held > 0) return;
        (file.model as Model).isGone = true;
        monaco.files.delete(path);
      },
    };
  },
}));

let code: CodeEditor;
const script = (id: number, text: string, more: Partial<Script> = {}): Script => ({
  id,
  text,
  language: "jass",
  readOnly: false,
  ...more,
});
const last = () => monaco.shown.at(-1) as Model;

beforeEach(async () => {
  useFolder();
  Object.assign(monaco, {
    files: new Map(),
    made: [],
    shown: [],
    opens: async () => {},
    reverts: async () => {},
  });
  code = await CodeEditor.start(() => {});
});

describe("the documents of the scripts", () => {
  it("are other ones for the scripts of another map by the same ids", async () => {
    await code.show(script(2, "// A"));
    const first = last();
    // The page has the one go and shows the other without waiting.
    void code.closeAll();
    await code.show(script(2, "// B"));
    expect(last()).not.toBe(first);
    expect([first.isGone, last().isGone, last().getValue()]).toEqual([true, false, "// B"]);
    expect([first.edits, last().edits]).toEqual([[], []]);
  });

  it("do not show once they were closed while they opened", async () => {
    let come = () => {};
    monaco.opens = () =>
      new Promise((resolve) => {
        come = resolve;
      });
    const showing = code.show(script(2, "// A"));
    await vi.waitFor(() => expect(come).not.toBeUndefined());
    await Promise.resolve();
    const closing = code.close(2);
    come();
    await Promise.all([showing, closing]);
    expect(monaco.shown).toEqual([]);
    expect(monaco.files.size).toBe(0);
  });

  it("are opened anew once one could not be, and in another language", async () => {
    monaco.opens = () => Promise.reject(new Error("No room."));
    await expect(code.show(script(2, "// A"))).rejects.toThrow("No room.");
    monaco.opens = async () => {};
    await code.show(script(2, "// A"));
    expect([...monaco.files.keys()]).toEqual(["/map/script-2.j"]);
    await code.show(script(2, "-- A", { language: "lua" }));
    await vi.waitFor(() => expect([...monaco.files.keys()]).toEqual(["/map/script-2.lua"]));
    expect(last().getValue()).toBe("-- A");
  });

  it("are filled only with another text, whatever its lines end in", async () => {
    const text = "one\r\ntwo\nthree";
    await code.show(script(2, text));
    await code.show(script(3, "// other"));
    await code.show(script(2, text));
    expect(last().edits).toEqual([]);
    await code.show(script(2, "one\ntwo"));
    expect(last().edits).toEqual(["one\ntwo"]);
  });
});
