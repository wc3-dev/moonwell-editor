// @vitest-environment jsdom
import { flushSync } from "svelte";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import { nameOf, ScriptEditor } from "./editor.svelte.ts";
import { SharedCode } from "./sharedCode.ts";
import { FakeTriggers, itemOf, triggerOf } from "./testing.ts";

const calls = vi.hoisted(() => ({
  all: [] as string[],
  /** Why Monaco does not start; "" when it does. */
  fails: "",
}));

vi.mock("./monaco/codeEditor.ts", () => ({
  CodeEditor: {
    start: async () => {
      if (calls.fails) throw new Error(calls.fails);
      return { close: (_of: string, id: number) => calls.all.push(`close ${id}`) };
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
  calls.fails = "";
  map = new FakeTriggers(items);
  map.tree.headerCode = "// top";
  editor = new ScriptEditor(map.shell, new SharedCode());
});

describe("the scripts opened", () => {
  it("are in their order after the map's own, and the last one shows with its text, on this page", async () => {
    editor.open(2);
    editor.open(0);
    await shows("Map Script", "// top");
    editor.open(3);
    await shows("Second", "// Second");
    expect(names()).toEqual(["Map Script", "First", "Second"]);
    expect(map.shown).toEqual(["showScripts", "showScripts", "showScripts"]);
  });

  it("have one in them once, which is gone to", async () => {
    editor.open(2);
    editor.open(3);
    editor.open(2);
    await shows("First", "// First");
    expect(names()).toEqual(["Map Script", "First", "Second"]);
    editor.show(3);
    await shows("Second", "// Second");
  });

  it("are closed one by one, and then the map's own shows", async () => {
    editor.open(2);
    editor.open(3);
    await shows("Second", "// Second");
    editor.close(3);
    await shows("First", "// First");
    editor.close(2);
    await shows("Map Script", "// top");
    expect(names()).toEqual(["Map Script"]);
  });

  it("are places to go back to, for as long as they are open", async () => {
    editor.open(2);
    await shows("First", "// First");
    const visit = vi.spyOn(map.shell, "visit");
    editor.open(3);
    await shows("Second", "// Second");
    editor.show(2);
    editor.open(4);
    await shows("Third", "// Third");
    editor.close(4);
    const places = visit.mock.calls.map(([place]) => place);
    expect(places.map((place) => place.key)).toEqual([
      ...["scripts:3", "scripts:2", "scripts:4", "scripts:3"],
    ]);
    expect(places.map((place) => place.there?.())).toEqual([true, true, false, true]);
    places[1]?.show();
    await shows("First", "// First");
  });

  it("have the map's own before the user opens any, which is a place to go back to", async () => {
    expect([editor.scripts, editor.shown, editor.placeNow()]).toEqual([[], null, null]);
    await shows("Map Script", "// top");
    expect(names()).toEqual(["Map Script"]);
    expect(editor.placeNow()?.key).toBe("scripts:0");
    expect(editor.placeNow()?.there?.()).toBe(true);
  });

  it("ask nothing of the core until something shows them", async () => {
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
    expect(names()).toEqual(["Map Script", "First", "Other", "Third"]);
  });

  it("closes it when it is deleted, and an undo has it open again", async () => {
    map.change({ items: items.filter((item) => item.id !== 3) });
    await shows("Third", "// Third");
    expect(names()).toEqual(["Map Script", "First", "Third"]);
    map.change({ items });
    await shows("Second", "// Second");
  });

  it("leaves nothing of one that is deleted for a new one by its id", async () => {
    await editor.code.start();
    map.answers.setCode = () => refused("badTriggerText", "Not that.");
    void editor.send(3, "?");
    await shows("Second", "?");
    map.change({ items: items.filter((item) => item.id !== 3) });
    await shows("Third", "// Third");
    await vi.waitFor(() => expect(calls.all).toEqual(["close 3"]));
    map.change({ items: [...items.filter(({ id }) => id !== 3), itemOf(3, 1, "script", "New")] });
    editor.open(3);
    await shows("New", "// New");
  });

  it("does not open a new trigger that gets the id of one deleted", async () => {
    const others = items.filter(({ id }) => id !== 3);
    map.change({ items: others });
    await shows("Third", "// Third");
    map.change({ items: [...others, itemOf(3, 1, "trigger", "Untitled Trigger 001")] });
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(names()).toEqual(["Map Script", "First", "Third"]);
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

  it("read again gets what was typed in its own script before its triggers are there anew", async () => {
    await shows("Map Script", "// top");
    const { script } = editor;
    map.open("A");
    expect(editor.tree).toBeNull();
    script?.send("// typed");
    await vi.waitFor(() => expect(map.asked("setHeader")).toEqual([{ code: "// typed" }]));
    expect(map.asked("setCode")).toEqual([]);
  });

  it("another has only its own open", async () => {
    editor.open(2);
    await shows("First", "// First");
    map.open("B");
    await shows("Map Script", "// top");
    expect(names()).toEqual(["Map Script"]);
    editor.open(3);
    await shows("Second", "// Second");
    expect(names()).toEqual(["Map Script", "Second"]);
  });

  it("keeps what is typed in its own when another script is opened, also after another map", async () => {
    editor.open(2);
    await shows("First", "// First");
    map.open("B");
    await shows("Map Script", "// top");
    void editor.send(0, "// typed");
    editor.open(3);
    editor.show(0);
    expect(editor.text).toBe("// typed");
  });
});

it("sends nothing to another map that was typed in the one before", async () => {
  editor.open(2);
  await shows("First", "// First");
  const { script } = editor;
  map.open("B");
  // The page goes with the old map, and Monaco lets go of the script that showed.
  script?.send("// typed in the map before");
  await new Promise((resolve) => setTimeout(resolve, 20));
  expect(map.asked("setCode")).toEqual([]);
});

it("Monaco is started again once it did not", async () => {
  calls.fails = "No workers.";
  await expect(editor.code.start()).rejects.toThrow("No workers.");
  await expect(editor.code.start()).rejects.toThrow("No workers.");
  calls.fails = "";
  await expect(editor.code.start()).resolves.toBeDefined();
});

describe("what is typed", () => {
  beforeEach(async () => {
    await editor.code.start();
    editor.open(0);
    editor.open(2);
    await shows("First", "// First");
  });

  it("goes to the map: the map's own script by itself, without its comment", async () => {
    void editor.send(0, "// new top");
    void editor.send(2, "// new");
    await vi.waitFor(() => expect(map.asked("setCode")).toEqual([{ id: 2, code: "// new" }]));
    expect(map.asked("setHeader")).toEqual([{ code: "// new top" }]);
  });

  it("is what shows from then on, and not the older text of the map, until the map has another", async () => {
    let code = "// First";
    map.answers.trigger = ({ id }: { id: number }) => answered(triggerOf(id, { code }));
    map.answers.setCode = (sent: { code: string }) => {
      code = sent.code;
      return answered();
    };
    const seen: (string | null)[] = [];
    const stop = $effect.root(() => {
      $effect(() => {
        seen.push(editor.text);
      });
    });
    const settled = () => new Promise((resolve) => setTimeout(resolve, 20));
    flushSync();
    void editor.send(2, "// new");
    flushSync();
    // Before the core has answered.
    void editor.send(2, "// newer");
    flushSync();
    await settled();
    expect(seen).toEqual(["// First", "// new", "// newer"]);
    stop();

    // While nothing shows it.
    void editor.send(2, "// newest");
    await settled();
    expect(editor.text).toBe("// newest");
    code = "// undone";
    map.change();
    await shows("First", "// undone");
  });

  it("is said when the core refuses it, and stays", async () => {
    map.answers.setCode = () => refused("badTriggerText", "Not that.");
    void editor.send(2, "?");
    await vi.waitFor(() => expect(map.said).toEqual([{ text: "Not that.", warn: true }]));
    expect(editor.text).toBe("?");
    // But not in another map, which has another script by its id.
    map.open("B");
    editor.open(2);
    await shows("First", "// First");
  });

  it("gives way to the map's text once the triggers are others, also after the core refused it", async () => {
    map.answers.setCode = () => refused("badTriggerText", "Not that.");
    void editor.send(2, "?");
    await shows("First", "?");
    await vi.waitFor(() => expect(map.said).toHaveLength(1));
    map.change();
    await shows("First", "// First");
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
