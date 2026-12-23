// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type MapInfo } from "../bridge/index.ts";
import { answered, FakeCore, refused } from "../bridge/testing.ts";
import type { OpenMap } from "../controls/index.ts";
import { fieldOf } from "../fields/testing.ts";
import { ObjectLists } from "../lists/index.ts";
import { ObjectEditor } from "./objects.svelte.ts";

const open = (path: string, version = 1): OpenMap => ({
  info: { name: path, path, archive: false, title: null, problems: [] } satisfies MapInfo,
  state: {
    dirty: false,
    canUndo: false,
    canRedo: false,
    parts: { objects: { version, changes: 0 } },
  },
});

let core: FakeCore;
let life: string;
let map = $state.raw<OpenMap>(open("A"));
let editor: ObjectEditor;

/** The object that shows. */
function shown(): string | undefined {
  const view = editor.shown;
  return view ? `${view.id} ${view.fields[0]?.value}` : undefined;
}
const shows = (text: string) => vi.waitFor(() => expect(shown()).toBe(text));

beforeEach(() => {
  life = "420";
  core = new FakeCore(({ command, args }) => {
    const { id, value } = args as { id: string; value: string };
    if (command === "objects.set" && value !== "lots") {
      life = value;
      map = { info: map.info, state: open("", 2).state };
      return answered();
    }
    if (command === "objects.object" && id !== "gone") {
      const fields = [fieldOf({ id: "uhpm", value: life })];
      return answered({ kind: "unit", id, fields });
    }
    return refused("noObject", `No ${id}.`);
  });
  connect(core);
  map = open("A");
  const shell = {
    get map() {
      return map;
    },
    say: () => {},
  };
  editor = new ObjectEditor(shell, new ObjectLists(shell));
});

describe("the object page", () => {
  it("shows the object picked", async () => {
    expect(shown()).toBeUndefined();
    editor.pick("hfoo");
    await shows("hfoo 420");
  });

  it("shows the one before until the next is there", async () => {
    editor.pick("hfoo");
    await shows("hfoo 420");
    editor.pick("hkni");
    expect(shown()).toBe("hfoo 420");
    await shows("hkni 420");
  });

  it("says why an object cannot be shown", async () => {
    editor.pick("gone");
    await vi.waitFor(() => expect(editor.problem).toBe("No gone."));
  });

  it("starts with none in another map, and keeps its object when the map is read again", async () => {
    editor.pick("hfoo");
    await shows("hfoo 420");
    map = open("A", 9);
    expect(editor.id).toBe("hfoo");
    map = open("B");
    expect([editor.id, editor.shown]).toEqual([null, null]);
    editor.pick("hkni");
    expect(editor.shown).toBeNull();
  });

  it("has the new value once an edit is said to be done, or says why it was refused", async () => {
    editor.pick("hfoo");
    await shows("hfoo 420");
    const view = editor.shown;
    if (!view) throw new Error("Nothing shows.");

    expect(await editor.set(view, "uhpm", 0, "500")).toBeNull();
    expect(shown()).toBe("hfoo 500");
    expect(await editor.set(view, "uhpm", 0, "lots")).toBe("No hfoo.");
  });
});
