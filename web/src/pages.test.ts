// @vitest-environment jsdom
/** The pages in the window: what they hold while the map changes, and what becomes of it once another one shows. */
import { cleanup, fireEvent, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { MapState } from "./bridge/index.ts";
import { answered, mapAt } from "./bridge/testing.ts";
import { ObjectLists } from "./lists/index.ts";
import { ScriptEditor, scripts } from "./scripts/index.ts";
import { FakeCode, triggerOf } from "./scripts/testing.ts";
import type { Step } from "./shell/history.svelte.ts";
import { aSubject, changed, press, showWindow } from "./shell/testing.ts";
import { triggers } from "./triggers/index.ts";
import {
  aMoment,
  cardOf,
  catalogOf,
  fakeLayout,
  items,
  pickFromMenu,
  rowOf,
  scriptWith,
  typesIn,
} from "./triggers/testing.ts";

let code: FakeCode;

/** What the map has: its own script and the comment on it, the text of Spell and the comment on Start. */
let map: { code: string; comment: string; spell: string; start: string };
let version = 1;

const state = (dirty: boolean): MapState => {
  const part = { version, changes: dirty ? 1 : 0 };
  const parts = { triggers: part, objects: part, terrain: part, sounds: part, imports: part };
  return { dirty, canUndo: dirty, canRedo: false, title: null, options: null, parts };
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
    const editor = new ScriptEditor(shell, code);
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
  code = new FakeCode();
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

const status = () => screen.getByRole("status").textContent?.trim();
const shows = (name: string) => waitFor(() => screen.getByRole("button", { name, pressed: true }));

describe("what is typed in the trigger editor", () => {
  const comment = () => screen.findByRole<HTMLTextAreaElement>("textbox", { name: "Comment" });
  const typesNew = async (box: HTMLTextAreaElement) => {
    box.focus();
    await typesIn(box, "New");
  };

  it.each([
    ["the comment on the map's own script", "", async () => typesNew(await comment())],
    ["the map's own script", "", async () => typesNew(await scriptWith("// head"))],
    ["a trigger's comment", "Start", async () => typesNew(await comment())],
    ["a trigger that is text", "Spell", async () => typesNew(await scriptWith("// spell"))],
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
    // It has the caret on this page only.
    await waitFor(() => expect(code.attached.at(-1)).toBe(true));
    expect(page.shell.shows("showScripts")).toBe(true);
    await aMoment();
    return page;
  }

  it("stays where it is while the map changes", async () => {
    const { core } = await openSpell();
    const before = [code.attached.length, code.shown.length];
    version++;
    core.tell(changed(state(true)));
    flushSync();
    await aMoment();
    expect([code.attached.length, code.shown.length]).toEqual(before);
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
