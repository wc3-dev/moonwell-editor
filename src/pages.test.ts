// @vitest-environment jsdom
/** The pages in the window: what they hold while the map changes, and what becomes of it once another one shows. */
import { EditorView } from "@codemirror/view";
import { cleanup, fireEvent, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { MapState } from "./bridge/index.ts";
import { answered, mapAt } from "./bridge/testing.ts";
import { ObjectLists } from "./lists/index.ts";
import { ScriptEditor, scripts } from "./scripts/index.ts";
import type { Script } from "./scripts/monaco/codeEditor.ts";
import { triggerOf } from "./scripts/testing.ts";
import type { Step } from "./shell/history.svelte.ts";
import { aSubject, changed, press, showWindow } from "./shell/testing.ts";
import { triggers } from "./triggers/index.ts";
import { cardOf, catalogOf, fakeLayout, items, pickFromMenu, rowOf } from "./triggers/testing.ts";

const monaco = vi.hoisted(() => ({
  /** How often it was put in the page. */
  attached: 0,
  shown: [] as Script[],
  send: (_id: number, _text: string) => {},
}));

vi.mock("./scripts/monaco/codeEditor.ts", () => ({
  CodeEditor: {
    start: async (send: typeof monaco.send) => {
      monaco.send = send;
      return {
        attach: () => {
          monaco.attached++;
          return () => {};
        },
        show: async (script: Script) => monaco.shown.push(script),
        wear: async () => {},
        close: async () => {},
        closeAll: async () => {},
      };
    },
  },
}));

/** What the map has: its own script and the comment on it, the text of Spell and the comment on Start. */
let map: { code: string; comment: string; spell: string; start: string };
let version = 1;

const state = (dirty: boolean): MapState => {
  const part = { version, changes: dirty ? 1 : 0 };
  const parts = { triggers: part, objects: part, terrain: part, sounds: part, imports: part };
  return { dirty, canUndo: dirty, canRedo: false, parts };
};

/** The core's answer to an edit. */
const edited = (change: Partial<typeof map> = {}) => {
  Object.assign(map, change);
  version++;
  return answered(null, changed(state(true)));
};

const trees = () => ({
  items,
  problem: null,
  headerComment: map.comment,
  headerCode: map.code,
  language: "jass",
});

/** The window with a map open: the trigger editor shows, F3 goes to an empty page, and the scripts have theirs. */
async function open() {
  const own = {
    "map.open": ({ path }: { path: string }) => answered(mapAt(path), changed(state(false))),
    "triggers.catalog": () => answered(catalogOf()),
    "triggers.tree": () => answered(trees()),
    "triggers.cards": () =>
      answered([
        cardOf(2, "Start", { description: map.start }),
        cardOf(3, "Spell", { kind: "custom", code: map.spell }),
      ]),
    "triggers.trigger": ({ id }: { id: number }) =>
      answered(triggerOf(id, { kind: "custom", name: "Spell", code: map.spell })),
    "triggers.setHeader": (change: Partial<typeof map>) => edited(change),
    "triggers.setCode": ({ code }: { code: string }) => edited({ spell: code }),
    "triggers.setOptions": ({ options }: { options: { description: string } }) =>
      edited({ start: options.description }),
  };
  const empty = aSubject("showTerrain", "Terrain Editor");
  empty.page.keys = ["F3"];
  const page = await showWindow(own, undefined, (shell) => {
    const editor = new ScriptEditor(shell);
    return [triggers(shell, new ObjectLists(shell), editor), empty, scripts(editor)];
  });
  await page.shell.session.open("A");
  await screen.findByRole("treeitem", { name: "Map Script" });
  return page;
}

it("are walked through with back and forward, each as it was", async () => {
  const { shell } = await open();
  const names = (steps: Step[]) => steps.map(({ visit }) => visit.place.name());
  shell.show("showTerrain");
  shell.show("showTriggers");
  await fireEvent.click(await screen.findByRole("treeitem", { name: "Start" }));
  await fireEvent.click(await screen.findByRole("treeitem", { name: "Spell" }));
  await fireEvent.contextMenu(await rowOf("Spell"));
  await pickFromMenu("Open in Script Editor");
  flushSync();
  shell.show("showTerrain");
  expect(names(shell.history.behind)).toEqual([
    ...["Spell", "Spell", "Start", "Map Script", "Terrain Editor", "Map Script"],
  ]);
  for (const page of ["showScripts", "showTriggers", "showTriggers", "showTriggers"]) {
    shell.walk(-1);
    expect(shell.shows(page)).toBe(true);
  }
  shell.walk(-1);
  expect(shell.shows("showTerrain")).toBe(true);
  expect(shell.history.ahead).toHaveLength(5);
});

/** A browser takes the focus from a box in the middle of taking it off the page, which jsdom does not. */
function blurOnRemoval(): void {
  const { remove } = Element.prototype;
  vi.spyOn(Element.prototype, "remove").mockImplementation(function (this: Element) {
    const box = document.activeElement;
    if (box !== document.body && this.contains(box)) {
      if (box instanceof HTMLTextAreaElement) box.dispatchEvent(new Event("change"));
      (box as HTMLElement).blur();
    }
    remove.call(this);
  });
}

beforeEach(() => {
  fakeLayout();
  blurOnRemoval();
  map = { code: "// head", comment: "Top", spell: "// spell", start: "Old" };
  Object.assign(monaco, { attached: 0, shown: [] });
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

const status = () => screen.getByRole("status").textContent?.trim();
const shows = (name: string) => waitFor(() => screen.getByRole("button", { name, pressed: true }));

describe("what is typed in the trigger editor", () => {
  const comment = () => screen.findByRole("textbox", { name: "Comment" });
  const typesIn = async (box: HTMLElement, value: string) => {
    box.focus();
    await fireEvent.input(box, { target: { value } });
  };
  const typesInScript = async (insert: string) => {
    const box = await screen.findByRole("textbox", { name: "Script" });
    box.focus();
    EditorView.findFromDOM(box)?.dispatch({ changes: { from: 0, insert } });
  };

  it.each([
    ["the comment on the map's own script", "", async () => typesIn(await comment(), "New")],
    ["the map's own script", "", () => typesInScript("New")],
    ["a trigger's comment", "Start", async () => typesIn(await comment(), "New")],
    ["a trigger that is text", "Spell", () => typesInScript("New")],
  ])("is sent when a key goes to another page: %s", async (_, row, types) => {
    const { asked } = await open();
    if (row) await fireEvent.click(await rowOf(row));
    await types();
    await press("F3");
    await shows("Terrain Editor");
    const sent = ["setHeader", "setCode", "setOptions"].flatMap((each) =>
      asked(`triggers.${each}`),
    );
    expect(JSON.stringify(sent)).toContain("New");
    expect(sent).toHaveLength(1);
    await waitFor(() => expect(Object.values(map).join()).toContain("New"));
    expect(status()).not.toContain("state_unsafe");
  });
});

describe("the script editor", () => {
  async function openSpell() {
    const page = await open();
    await fireEvent.click(await rowOf("Spell"));
    await fireEvent.click(await screen.findByRole("button", { name: "Open in Script Editor" }));
    await waitFor(() => expect(monaco.shown).toHaveLength(1));
    return page;
  }

  it("stays where it is while the map changes", async () => {
    const { core } = await openSpell();
    expect(monaco.attached).toBe(1);
    version++;
    core.tell(changed(state(true)));
    flushSync();
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(monaco.attached).toBe(1);
    expect(monaco.shown).toHaveLength(1);
  });
});

describe("a menu", () => {
  it("whose entry goes to another page is closed when the user comes back", async () => {
    const { shell } = await open();
    await fireEvent.contextMenu(await rowOf("Spell"));
    await pickFromMenu("Open in Script Editor");
    await shows("Script Editor");
    shell.show("showTriggers");
    await rowOf("Spell");
    expect(screen.queryByRole("menu")).toBeNull();
  });
});
