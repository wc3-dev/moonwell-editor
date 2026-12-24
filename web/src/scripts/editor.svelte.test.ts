// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import { nameOf, ScriptEditor } from "./editor.svelte.ts";
import { FakeTriggers, itemOf } from "./testing.ts";

const calls = vi.hoisted(() => ({
  all: [] as string[],
  send: (_id: number, _text: string) => {},
}));

vi.mock("./monaco/codeEditor.ts", () => ({
  CodeEditor: {
    start: async (send: typeof calls.send) => {
      calls.send = send;
      return {
        close: (id: number) => calls.all.push(`close ${id}`),
        closeAll: () => calls.all.push("closeAll"),
      };
    },
  },
}));

const items = [
  itemOf(0, null, "root", "Arena"),
  itemOf(1, 0, "category", "Setup"),
  itemOf(2, 1, "script", "First"),
  itemOf(3, 1, "custom", "Second"),
  itemOf(4, 1, "script", "Third"),
];

let map: FakeTriggers;
let editor: ScriptEditor;

const names = () => editor.scripts.map(nameOf);
const shows = (name: string | undefined, text: string | null) =>
  vi.waitFor(() => {
    expect(editor.shown && nameOf(editor.shown)).toBe(name ?? null);
    expect(editor.text).toBe(text);
  });

beforeEach(() => {
  calls.all.length = 0;
  map = new FakeTriggers(items);
  map.tree.headerCode = "// top";
  editor = new ScriptEditor(map.shell);
});

describe("the scripts opened", () => {
  it("are in their order, and the last one shows with its text, on this page", async () => {
    editor.open(2);
    editor.open(0);
    await shows("Map Script", "// top");
    editor.open(3);
    await shows("Second", "// Second");
    expect(names()).toEqual(["First", "Map Script", "Second"]);
    expect(map.shown).toEqual(["showScripts", "showScripts", "showScripts"]);
  });

  it("have one in them once, which is gone to", async () => {
    editor.open(2);
    editor.open(3);
    editor.open(2);
    await shows("First", "// First");
    expect(names()).toEqual(["First", "Second"]);
    editor.show(3);
    await shows("Second", "// Second");
  });

  it("are closed one by one, and then there is nothing to show", async () => {
    editor.open(2);
    editor.open(3);
    await shows("Second", "// Second");
    editor.close(3);
    await shows("First", "// First");
    expect(editor.empty).toBe(false);
    editor.close(2);
    expect(editor.empty).toBe(true);
    await shows(undefined, null);
  });

  it("ask nothing of the core while there are none", async () => {
    expect([editor.empty, editor.scripts, editor.shown]).toEqual([true, [], null]);
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(map.core.asked).toEqual([]);
  });
});

describe("what happens to a script elsewhere", () => {
  beforeEach(async () => {
    for (const id of [2, 3, 4]) editor.open(id);
    editor.show(3);
    await shows("Second", "// Second");
  });

  it("happens here: it has its new name and text", async () => {
    map.change({ items: items.map((item) => (item.id === 3 ? { ...item, name: "Other" } : item)) });
    await shows("Other", "// Other");
    expect(names()).toEqual(["First", "Other", "Third"]);
  });

  it("closes it when it is deleted, and an undo has it open again", async () => {
    map.change({ items: items.filter((item) => item.id !== 3) });
    await shows("Third", "// Third");
    expect(names()).toEqual(["First", "Third"]);
    map.change({ items });
    await shows("Second", "// Second");
  });

  it("leaves one opened meanwhile the one that shows", async () => {
    map.change({ items: items.filter((item) => item.id !== 3) });
    editor.open(2);
    await shows("First", "// First");
  });
});

describe("the map", () => {
  it("read again has the same scripts open", async () => {
    editor.open(2);
    await shows("First", "// First");
    map.open("A");
    await shows("First", "// First");
  });

  it("another has none open, and its first closes the documents of the one before", async () => {
    await editor.code();
    editor.open(2);
    await shows("First", "// First");
    map.open("B");
    expect(editor.empty).toBe(true);
    expect(calls.all).toEqual([]);
    editor.open(3);
    await shows("Second", "// Second");
    expect(names()).toEqual(["Second"]);
    expect(calls.all).toEqual(["closeAll"]);
  });
});

describe("what is typed", () => {
  beforeEach(async () => {
    await editor.code();
    editor.open(0);
    editor.open(2);
    await shows("First", "// First");
  });

  it("goes to the map: the map's own script by itself, without its comment", async () => {
    calls.send(0, "// new top");
    calls.send(2, "// new");
    await vi.waitFor(() => expect(map.asked("setCode")).toEqual([{ id: 2, code: "// new" }]));
    expect(map.asked("setHeader")).toEqual([{ code: "// new top" }]);
  });

  it("is said when the core refuses it", async () => {
    map.answers.setCode = () => refused("badTriggerText", "Not that.");
    calls.send(2, "?");
    await vi.waitFor(() => expect(map.said).toEqual([{ text: "Not that.", warn: true }]));
  });

  it("goes when a script closes", async () => {
    editor.close(2);
    await vi.waitFor(() => expect(calls.all).toEqual(["close 2"]));
  });
});

it("a tree that cannot be read says why", async () => {
  map.answers.tree = () => refused("noCatalog", "No game.");
  editor.open(2);
  await vi.waitFor(() => expect(editor.problem).toBe("No game."));
  map.answers.tree = () => answered(map.tree);
  map.change();
  await shows("First", "// First");
});
