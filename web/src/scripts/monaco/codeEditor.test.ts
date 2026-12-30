// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { useFolder } from "../../settings/testing.ts";
import { CodeEditor, type Script } from "./codeEditor.ts";
import jass from "./jass.language-configuration.json";

/** A text in Monaco's file system, which has all its lines end as the first does. */
class Model {
  readonly edits: string[] = [];
  /** Its text whenever a step of its undo ended. */
  readonly steps: string[] = [];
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
  pushStackElement = () => this.steps.push(this.#text);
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
  /** What the editor is made with. */
  options: {} as Record<string, unknown>,
  /** What was done with the editor, and what the browser says of it. */
  done: [] as string[],
  left: { text: () => {}, all: () => {} },
}));

vi.mock("./setup.ts", () => ({ startMonaco: async () => {}, setMonacoTheme: async () => {} }));
vi.mock("@codingame/monaco-vscode-editor-api", () => ({
  Uri: { file: (path: string) => ({ path }) },
  editor: {
    create: (_: unknown, options: Record<string, unknown>) => {
      monaco.options = options;
      return {
        onDidBlurEditorText: (left: () => void) => {
          monaco.left.text = left;
        },
        onDidBlurEditorWidget: (left: () => void) => {
          monaco.left.all = left;
        },
        updateOptions: () => {},
        setModel: (model: unknown) => monaco.shown.push(model),
        saveViewState: () => null,
        restoreViewState: () => {},
        layout: () => monaco.done.push("layout"),
        focus: () => monaco.done.push("focus"),
      };
    },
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
let sent: [id: number, text: string][] = [];
const script = (id: number, text: string, more: Partial<Script> = {}) => ({
  of: "triggers" as const,
  id,
  map: 1,
  text,
  language: "jass" as const,
  readOnly: false,
  send: (typed: string) => void sent.push([id, typed]),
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
  sent = [];
  code = await CodeEditor.start();
});

describe("the documents of the scripts", () => {
  it("are other ones for the scripts of another map by the same ids", async () => {
    await code.show(script(2, "// A"));
    const first = last();
    await code.show(script(2, "// B", { map: 2 }));
    expect(last()).not.toBe(first);
    await vi.waitFor(() => expect(first.isGone).toBe(true));
    expect([last().isGone, last().getValue()]).toEqual([false, "// B"]);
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
    const closing = code.close("triggers", 2);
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
    expect([...monaco.files.keys()]).toEqual(["/map-1/triggers-2.j"]);
    await code.show(script(2, "-- A", { language: "lua" }));
    await vi.waitFor(() => expect([...monaco.files.keys()]).toEqual(["/map-1/triggers-2.lua"]));
    expect(last().getValue()).toBe("-- A");
  });

  it("clears the previous map's script when attaching for another map or while loading", async () => {
    await code.show(script(2, "// map 1", { of: "ai", map: 1 }));
    const detach = code.attach(document.body, "ai", true, 1);
    expect(monaco.shown.at(-1)).not.toBeNull();
    detach();

    const detachOther = code.attach(document.body, "ai", true, null);
    expect(monaco.shown.at(-1)).toBeNull();
    detachOther();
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

  it("are other files for another map and for what follows a deleted script, as VS Code keeps their undo", async () => {
    const paths: string[] = [];
    const shows = async (map = 1) => {
      await code.show(script(2, "// A", { map }));
      paths.push(...monaco.files.keys());
    };
    await shows();
    // One that the user closes and opens again is the same.
    await code.close("triggers", 2);
    await shows();
    expect(paths[1]).toBe(paths[0]);
    await code.close("triggers", 2);
    await shows(2);
    await code.close("triggers", 2, true);
    await shows(2);
    expect(new Set(paths).size).toBe(3);
  });

  it("have the map's text put in as a step of its own, which an undo takes back alone", async () => {
    await code.show(script(2, "// A"));
    expect(last().steps).toEqual([]);
    await code.show(script(2, "// B"));
    expect(last().steps).toEqual(["// A", "// B"]);
  });
});

describe("the editor", () => {
  it("measures itself in the page before the caret gets the focus, which the browser scrolls to", async () => {
    await code.show(script(2, "// A"));
    const detach = code.attach(document.createElement("div"), "triggers");
    detach();
    monaco.done.length = 0;
    code.attach(document.createElement("div"), "triggers");
    expect(monaco.done).toEqual(["layout", "focus"]);
  });

  it("leaves the focus where it is on a page that keeps it, until the next one takes it", async () => {
    code.attach(document.createElement("div"), "triggers", false);
    monaco.done.length = 0;
    await code.show(script(2, "// A"));
    await code.show(script(3, "// B"));
    expect(monaco.done).toEqual([]);
    code.attach(document.createElement("div"), "triggers", false);
    expect(monaco.done).toEqual(["layout"]);
    code.attach(document.createElement("div"), "triggers");
    expect(monaco.done).toEqual(["layout", "layout", "focus"]);
  });

  it("leaves the window's keys to the window, though it has a use for some", () => {
    const element = document.createElement("div");
    code.attach(element, "triggers");
    // Without names, as the window then keeps all that it keeps from any text box.
    expect(element.querySelector<HTMLElement>("[data-leaves-keys]")?.dataset.leavesKeys).toBe("");
  });

  it("shows nothing of another page's, whose scripts stay as they were left", async () => {
    await code.show(script(2, "// A"));
    const first = last();
    first.pushEditOperations(null, [{ text: "// typed" }]);
    code.attach(document.createElement("div"), "ai");
    expect(last()).toBeNull();
    expect(sent).toEqual([[2, "// typed"]]);
    const own = { of: "ai" as const, id: "ais\\rush.ai" };
    await code.show({ ...script(2, "// AI"), ...own });
    expect([...monaco.files.keys()]).toEqual(["/map-1/triggers-2.j", "/map-1/ai-ais/rush.ai.j"]);
    await code.show(script(2, "// typed"));
    expect(last()).toBe(first);
    expect(first.edits).toEqual(["// typed"]);
  });

  it("sends what was typed when the text is left, and what was replaced when all of it is", async () => {
    await code.show(script(2, "// A"));
    last().pushEditOperations(null, [{ text: "// typed" }]);
    monaco.left.text();
    last().pushEditOperations(null, [{ text: "// replaced" }]);
    monaco.left.all();
    expect(sent).toEqual([
      [2, "// typed"],
      [2, "// replaced"],
    ]);
  });

  it("shows no script while another one or one of another map is yet to come, and gets nothing typed then", async () => {
    await code.show(script(2, "// A"));
    const first = last();
    // The same one stays, as while its map is read again.
    code.showNone("triggers", { map: 1, id: 2 });
    code.showNone("triggers", { map: 1, id: null });
    expect(last()).toBe(first);
    first.pushEditOperations(null, [{ text: "// typed" }]);
    code.showNone("triggers", { map: 1, id: 3 });
    expect(last()).toBeNull();
    expect(sent).toEqual([[2, "// typed"]]);
    for (const none of [{ map: 2, id: null }, null]) {
      await code.show(script(2, "// typed"));
      expect(last()).toBe(first);
      code.showNone("triggers", none);
      expect(last()).toBeNull();
    }
  });

  it("does not show one that opened too late", async () => {
    let come = () => {};
    monaco.opens = () =>
      new Promise((resolve) => {
        come = resolve;
      });
    const showing = code.show(script(2, "// A"));
    await Promise.resolve();
    await Promise.resolve();
    code.showNone("triggers", { map: 1, id: 3 });
    come();
    await showing;
    expect(monaco.shown).toEqual([]);
  });

  it("starts a new line with Enter, whatever word it offers", () => {
    expect(monaco.options.acceptSuggestionOnEnter).toBe("off");
  });

  it("offers no links, as the app opens none", () => {
    expect(monaco.options.links).toBe(false);
  });

  it("has no headings in the minimap, where JASS folds by its functions and blocks", () => {
    expect(new RegExp(jass.folding.markers.start).test("function Foo takes nothing")).toBe(true);
    expect(monaco.options.minimap).toEqual({ showRegionSectionHeaders: false });
  });

  it("folds a constant function as any other, and indents what is in it", () => {
    const patterns = [jass.folding.markers.start, jass.indentationRules.increaseIndentPattern];
    const has = (line: string) => patterns.map((pattern) => new RegExp(pattern).test(line));
    expect(has("constant function Damage takes nothing returns integer")).toEqual([true, true]);
    expect(has("    constant integer DAMAGE = 5")).toEqual([false, false]);
    expect(has("constant native GetUnitX takes unit whichUnit returns real")).toEqual([
      false,
      false,
    ]);
  });
});
