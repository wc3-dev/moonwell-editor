// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import type { Place } from "../controls/index.ts";
import type { Script, ToCome } from "../scripts/index.ts";
import { file, inMap, showAi, viewOf } from "./testing.ts";

const monaco = vi.hoisted(() => ({
  shown: [] as Script[],
  /** What was to come each time that no script showed. */
  left: [] as (ToCome | null)[],
  attached: [] as string[],
  takesFocus: true,
}));

vi.mock("../scripts/monaco/codeEditor.ts", () => ({
  CodeEditor: {
    start: async () => ({
      attach: (_element: HTMLElement, of: string, takesFocus: boolean) => {
        monaco.attached.push(of);
        monaco.takesFocus = takesFocus;
        return () => monaco.attached.pop();
      },
      show: async (script: Script) => monaco.shown.push(script),
      showNone: (_of: string, awaited: ToCome | null) => monaco.left.push(awaited),
      wear: async () => {},
      close: async () => {},
    }),
  },
}));

const blue = "war3mapImported\\u03_blue.ai";
const teal = "war3mapImported\\u03_teal.ai";

beforeEach(() => {
  Object.assign(monaco, { shown: [], left: [], attached: [], takesFocus: true });
});
afterEach(cleanup);

const last = () => monaco.shown.at(-1);
const row = (name: string) => screen.findByRole("treeitem", { name });
const names = () =>
  screen.getAllByRole("treeitem").map((each) => each.textContent?.trim().replace(/\s+/g, " "));

/** Shows a map with two scripts beside its AIs, or in place of them. */
function showScripts(withAis = false) {
  const shown = showAi();
  if (!withAis) shown.ais.views = [];
  shown.ais.scripts = { [blue]: "// blue", [teal]: "// teal" };
  shown.ais.change();
  return shown;
}

describe("the scripts that are beside no AI", () => {
  it("are in the contents after the AIs, and one that is picked shows as a text", async () => {
    const { ais, editor, ready } = showScripts(true);
    ais.starters = ["Mission Start"];
    await fireEvent.click(await row("u03_teal.ai Script"));
    await waitFor(() =>
      expect(last()).toMatchObject({
        id: teal,
        text: "// teal",
        language: "jass",
        readOnly: false,
      }),
    );
    expect(monaco.attached).toEqual(["ai"]);
    expect(names()).toEqual([
      "Rush rush.wai",
      "Old In the map",
      "u03_blue.ai Script",
      "u03_teal.ai Script",
    ]);
    expect((await row("u03_teal.ai Script")).ariaSelected).toBe("true");
    const inspector = screen.getByRole("complementary", { name: "Values" });
    within(inspector).getByText(teal);
    await within(inspector).findByText("Mission Start");
    // Nothing of what is done with an AI can be done with it.
    expect([editor.ai, editor.place, editor.shown]).toEqual([null, null, null]);
    expect(["copyAi", "exportAi", "removeAi", "closeAi"].map(ready)).toEqual(Array(4).fill(false));
  });

  it("are gone along with the arrow keys, and back to the AIs", async () => {
    const { editor } = showScripts(true);
    await row("u03_teal.ai Script");
    const tree = screen.getByRole("tree");
    await fireEvent.keyDown(tree, { key: "End" });
    expect(editor.scripts.shown).toBe(teal);
    await fireEvent.keyDown(tree, { key: "ArrowUp" });
    expect(editor.scripts.shown).toBe(blue);
    // The list keeps the keys.
    await waitFor(() => expect(monaco.attached).toEqual(["ai"]));
    expect(monaco.takesFocus).toBe(false);
    await fireEvent.keyDown(tree, { key: "ArrowUp" });
    expect([editor.scripts.shown, editor.entry?.id]).toEqual([null, inMap.id]);
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    await fireEvent.keyDown(tree, { key: "Home" });
    expect(editor.entry?.id).toBe(file.id);
    expect(monaco.attached).toEqual([]);
  });

  it("show at once in a map without an AI, which has something to say only without them too", async () => {
    const { ais } = showScripts();
    await waitFor(() => expect(last()?.id).toBe(blue));
    expect(screen.queryByText(/^The map has no AI/)).toBeNull();
    ais.scripts = {};
    ais.change();
    await screen.findByText(/^The map has no AI/);
  });

  it("are places to go back to while the map has them", async () => {
    const { ais, editor } = showScripts(true);
    const places: Place[] = [];
    ais.shell.visit = (place) => void places.push(place);
    await fireEvent.click(await row("u03_teal.ai Script"));
    await fireEvent.click(await row("Rush rush.wai"));
    expect(editor.scripts.shown).toBeNull();
    expect(places.map((place) => place.name())).toEqual(["u03_teal.ai", "Rush · General"]);
    places[0]?.show();
    expect(editor.scripts.shown).toBe(teal);
    // Also when the user comes to the page by its button.
    expect(editor.placeNow()?.key).toBe(places[0]?.key);
    ais.scripts = { [blue]: "// blue" };
    ais.change();
    await waitFor(() => expect(places[0]?.there?.()).toBe(false));
    // The AI from before shows in its place.
    expect(editor.entry?.id).toBe(file.id);
  });

  it("give way to an AI that is made", async () => {
    const { ais, editor } = showScripts();
    await waitFor(() => expect(last()?.id).toBe(blue));
    await fireEvent.click(await row("u03_blue.ai Script"));
    const made = viewOf({ ...inMap, problem: null });
    ais.answers.create = () => {
      ais.views = [made];
      ais.change();
      return answered(made.entry.id);
    };
    await editor.files.create("orc");
    await waitFor(() => expect(editor.ai?.entry.id).toBe(made.entry.id));
    expect(editor.scripts.shown).toBeNull();
  });
});

describe("what is typed in a script", () => {
  it("goes to the map, and shows until the map has another text", async () => {
    const { ais, editor } = showScripts();
    await waitFor(() => expect(last()?.text).toBe("// blue"));
    last()?.send("// mine");
    expect(editor.scripts.script?.text).toBe("// mine");
    await waitFor(() => expect(ais.asked("setScript")).toEqual([{ path: blue, text: "// mine" }]));
    // An undo.
    ais.scripts = { [blue]: "// blue" };
    ais.change();
    await waitFor(() => expect(last()?.text).toBe("// blue"));
  });

  it("is said when the core refuses it", async () => {
    const { ais } = showScripts();
    await waitFor(() => expect(last()?.id).toBe(blue));
    ais.answers.setScript = () => refused("changedOnDisk", "Another program changed it.");
    last()?.send("// mine");
    await waitFor(() =>
      expect(ais.said).toEqual([{ text: "Another program changed it.", warn: true }]),
    );
  });

  it("goes to no other map than the one it was typed in", async () => {
    const { ais } = showScripts();
    await waitFor(() => expect(last()?.id).toBe(blue));
    const before = last();
    ais.open("B");
    before?.send("// mine");
    await waitFor(() => expect(last()?.map).not.toBe(before?.map));
    expect(ais.asked("setScript")).toEqual([]);
  });
});

describe("a script", () => {
  it("that cannot be edited can be looked at, and the page says why", async () => {
    const { ais } = showScripts();
    ais.answers.script = () =>
      answered({ path: blue, text: "// blue", problem: "For one language." });
    ais.change();
    await screen.findByText("For one language.");
    expect(last()?.readOnly).toBe(true);
  });

  it("that cannot be read does not show the one before in its place", async () => {
    const { ais } = showScripts();
    await waitFor(() => expect(last()?.id).toBe(blue));
    const { script } = ais.answers;
    ais.answers.script = (args) =>
      (args as { path: string }).path === teal
        ? refused("aiUnreadable", "Another program has it.")
        : (script?.(args) ?? answered({ path: blue, text: "// blue", problem: null }));
    monaco.left.length = 0;
    await fireEvent.click(await row("u03_teal.ai Script"));
    await waitFor(() => expect(monaco.left[0]).toEqual({ map: last()?.map, id: teal }));
    await screen.findByText("Another program has it.");
    await waitFor(() => expect(monaco.left.at(-1)).toBeNull());
  });

  it("that cannot be read says why", async () => {
    const { ais } = showScripts();
    ais.answers.script = () => refused("aiUnreadable", "Another program has it.");
    ais.change();
    await screen.findByText("Another program has it.");
  });
});
