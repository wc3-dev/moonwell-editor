// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { answered } from "../bridge/testing.ts";
import { showPage } from "../controls/testing.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { ScriptEditor } from "./editor.svelte.ts";
import { SharedCode, scripts } from "./index.ts";
import type { Script, ToCome } from "./monaco/codeEditor.ts";
import { FakeTriggers, holdBack, itemOf, triggerOf } from "./testing.ts";

const monaco = vi.hoisted(() => ({
  shown: [] as Script[],
  /** What was to come each time that no script showed. */
  left: [] as (ToCome | null)[],
  worn: [] as string[],
  attached: 0,
  starts: () => {},
}));

vi.mock("./monaco/codeEditor.ts", () => ({
  CodeEditor: {
    start: async () => {
      monaco.starts();
      return {
        attach: () => {
          monaco.attached++;
          return () => monaco.attached--;
        },
        show: async (script: Script) => monaco.shown.push(script),
        showNone: (_of: string, awaited: ToCome | null) => monaco.left.push(awaited),
        wear: async (theme: { id: string }) => monaco.worn.push(theme.id),
        close: async () => {},
      };
    },
  },
}));

let map: FakeTriggers;
let editor: ScriptEditor;

beforeEach(() => {
  useFolder();
  Object.assign(monaco, { shown: [], left: [], worn: [], attached: 0, starts: () => {} });
  map = new FakeTriggers([
    itemOf(0, null, "root", "Arena"),
    itemOf(1, 0, "script", "First"),
    itemOf(2, 0, "script", "Second"),
  ]);
  editor = new ScriptEditor(map.shell, new SharedCode());
});

afterEach(cleanup);

const last = () => monaco.shown.at(-1);
const button = (name: string) => screen.findByRole("button", { name });

describe("the page", () => {
  it("shows the map's own script while no other is open, which cannot be closed, and says how to open others", async () => {
    showPage(scripts(editor).page);
    await waitFor(() => expect(last()?.id).toBe(0));
    expect((await button("Map Script")).ariaCurrent ?? "true").toBe("true");
    expect(screen.queryByRole("button", { name: "Close Map Script" })).toBeNull();
    screen.getByText(/^Double-click a script/);
    editor.open(1);
    await button("Close First");
    expect(screen.queryByText(/^Double-click a script/)).toBeNull();
  });

  it("shows the script opened last, as the map has it, and marks it in the list", async () => {
    editor.open(1);
    editor.open(2);
    showPage(scripts(editor).page);
    const script = { of: "triggers", id: 2, text: "// Second", language: "jass", readOnly: false };
    await waitFor(() => expect(last()).toMatchObject(script));
    expect(monaco.attached).toBe(1);
    expect((await button("Second")).ariaCurrent ?? "true").toBe("true");
    expect(screen.getByRole("button", { current: true }).textContent).toContain("Second");
    screen.getByText("JASS");
  });

  it("goes to another with a click, and closes one with its button", async () => {
    editor.open(1);
    editor.open(2);
    showPage(scripts(editor).page);
    await fireEvent.click(await button("First"));
    await waitFor(() => expect(last()?.id).toBe(1));
    await fireEvent.click(await button("Close First"));
    await waitFor(() => expect(last()?.id).toBe(2));
    await fireEvent.click(await button("Close Second"));
    await waitFor(() => expect(last()?.id).toBe(0));
    expect(monaco.attached).toBe(1);
  });

  it("has the map's own script by the page's name for it", async () => {
    editor.open(0);
    showPage(scripts(editor).page);
    await button("Map Script");
  });

  it("takes Monaco off when it goes", async () => {
    editor.open(1);
    showPage(scripts(editor).page);
    await waitFor(() => expect(monaco.attached).toBe(1));
    cleanup();
    expect(monaco.attached).toBe(0);
  });
});

describe("a script", () => {
  it("of triggers that cannot be edited can only be read, and the page says why", async () => {
    map.tree = { ...map.tree, problem: "They are in an older format.", language: "lua" };
    editor.open(1);
    showPage(scripts(editor).page);
    await waitFor(() => expect(last()).toMatchObject({ readOnly: true, language: "lua" }));
    screen.getByText("They are in an older format.");
    screen.getByText("Lua");
  });

  it("that is new never shows with the text of a deleted one that had its id", async () => {
    editor.open(2);
    showPage(scripts(editor).page);
    await waitFor(() => expect(last()?.text).toBe("// Second"));
    // Another one shows when it is deleted.
    editor.open(1);
    await waitFor(() => expect(last()?.text).toBe("// First"));
    const others = map.tree.items.filter(({ id }) => id !== 2);
    map.change({ items: others });
    await waitFor(() => expect(screen.queryByRole("button", { name: "Second" })).toBeNull());
    map.answers.trigger = ({ id }: { id: number }) =>
      answered(triggerOf(id, { code: id === 2 ? "" : "// First" }));
    map.change({ items: [...others, itemOf(2, 0, "script", "New")] });
    monaco.shown.length = 0;
    editor.open(2);
    await waitFor(() => expect(last()).toMatchObject({ id: 2, text: "" }));
    expect(monaco.shown.map(({ text }) => text)).not.toContain("// Second");
  });

  it("gives way at once to the one that is picked, and to those of another map", async () => {
    editor.open(1);
    showPage(scripts(editor).page);
    await waitFor(() => expect(last()?.text).toBe("// First"));
    const { map: before } = last() as Script;
    const release = holdBack(map);
    monaco.left.length = 0;
    editor.open(2);
    await waitFor(() => expect(monaco.left).toEqual([{ map: before, id: 2 }]));
    await release();
    await waitFor(() => expect(last()?.text).toBe("// Second"));
    monaco.left.length = 0;
    map.open("B");
    await waitFor(() => expect(monaco.left[0]).toEqual({ map: editor.awaited().map, id: null }));
    expect(editor.awaited().map).not.toBe(before);
  });

  it("is drawn in the code theme the settings say", async () => {
    editor.open(1);
    showPage(scripts(editor).page);
    await waitFor(() => expect(monaco.worn).toEqual(["dark-plus"]));
    settings.codeTheme = "nord";
    flushSync();
    await waitFor(() => expect(monaco.worn).toEqual(["dark-plus", "nord"]));
  });

  it("says why Monaco did not start", async () => {
    monaco.starts = () => {
      throw new Error("No workers.");
    };
    editor.open(1);
    showPage(scripts(editor).page);
    await screen.findByText("No workers.");
  });
});
