// @vitest-environment jsdom
import { undo } from "@codemirror/commands";
import { EditorView } from "@codemirror/view";
import { cleanup, fireEvent, screen, waitFor } from "@testing-library/svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { CardView, TriggerView } from "../bridge/index.ts";
import { answered } from "../bridge/testing.ts";
import { sendTyped } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import type { FakeTriggers } from "../scripts/testing.ts";
import { aMoment, cards, onStage, rowOf, showTriggers } from "./testing.ts";

const monaco = vi.hoisted(() => ({ send: (_id: number, _text: string) => {} }));
vi.mock("../scripts/monaco/codeEditor.ts", () => ({
  CodeEditor: {
    start: async (send: typeof monaco.send) => {
      monaco.send = send;
      return { close() {}, closeAll() {} };
    },
  },
}));

afterEach(cleanup);

const viewOf = (box: HTMLElement) => EditorView.findFromDOM(box) as EditorView;
const textIn = (view: EditorView) => view.state.doc.toString();
const box = () => screen.getByRole("textbox", { name: "Script" });

const typesIn = (view: EditorView, from: number, insert: string) =>
  view.dispatch({ changes: { from, insert }, userEvent: "input.type" });

/** The page with a trigger that is text on the stage. */
async function showSpell() {
  const page = await showTriggers();
  await fireEvent.click(await rowOf("Spell"));
  await onStage("Spell");
  return page;
}

/** The core is at a save: what it is sent waits until the function that this gives is called. */
function atSave({ core }: FakeTriggers): () => void {
  const send = core.send;
  const waiting: string[] = [];
  core.send = (text) => void waiting.push(text);
  return () => {
    core.send = send;
    for (const text of waiting) core.send(text);
  };
}

describe("the box's own undo", () => {
  it("is used only while the cursor is in it", async () => {
    await showTriggers();
    const script = await screen.findByRole("textbox", { name: "Script" });
    const view = viewOf(script);
    typesIn(view, 7, " typed");
    // What Chromium sends to the box that was typed in last, also while the cursor is in an empty one.
    const asked = { inputType: "historyUndo", bubbles: true, cancelable: true };
    const undoOfBrowser = () => fireEvent(script, new InputEvent("beforeinput", asked));
    screen.getByRole("textbox", { name: "Filter triggers" }).focus();
    await undoOfBrowser();
    expect(textIn(view)).toBe("// head typed");
    script.focus();
    await undoOfBrowser();
    expect(textIn(view)).toBe("// head");
  });

  it("puts nothing back that the map's undo put back already", async () => {
    const { map } = await showTriggers({}, { headerCode: "one\ntwo\nthree" });
    const script = await screen.findByRole("textbox", { name: "Script" });
    const view = viewOf(script);
    view.dispatch({ changes: { from: 4, to: 8 }, userEvent: "delete.selection" });
    await fireEvent.blur(script);
    map.change({ headerCode: "one\nthree" });
    await aMoment();
    map.change({ headerCode: "one\ntwo\nthree" });
    await waitFor(() => expect(textIn(view)).toBe("one\ntwo\nthree"));
    undo(view);
    expect(textIn(view)).toBe("one\ntwo\nthree");
  });
});

it("shows what an undo made of a script, also when more was typed while a save was on its way", async () => {
  const { map } = await showTriggers();
  const script = await screen.findByRole("textbox", { name: "Script" });
  const view = viewOf(script);
  typesIn(view, 0, "a");
  // The save asks for what is typed.
  sendTyped();
  typesIn(view, 1, "b");
  map.change({ headerCode: "a// head" });
  await aMoment();
  await fireEvent.blur(script);
  map.change({ headerCode: "ab// head" });
  await aMoment();
  map.change({ headerCode: "a// head" });
  await waitFor(() => expect(textIn(view)).toBe("a// head"));
});

it("keeps the cursor where it is once the map has what was typed", async () => {
  const { map } = await showSpell();
  map.answers.setCode = ({ code }: { code: string }) => {
    const [start, spell] = cards as [CardView, CardView];
    const trigger = { ...(spell.trigger as TriggerView), code };
    map.answers.cards = () => answered([start, { ...spell, trigger }]);
    return answered();
  };
  const view = viewOf(box());
  view.dispatch({ changes: { from: 8, insert: "!" }, selection: { anchor: 9 } });
  sendTyped();
  await aMoment();
  expect(map.asked("setCode")).toHaveLength(1);
  expect([textIn(view), view.state.selection.main.head]).toEqual(["// spell!", 9]);
});

it("takes nothing of what is dragged on the page", async () => {
  await showSpell();
  const carried: Record<string, string> = {};
  const dataTransfer = {
    setData: (type: string, text: string) => (carried[type] = text),
    getData: (type: string) => carried[type === "Text" ? "text/plain" : type] ?? "",
    files: [],
  };
  const event = (type: string) =>
    Object.assign(new MouseEvent(type, { bubbles: true, cancelable: true }), { dataTransfer });
  await fireEvent(await rowOf("Start"), event("dragstart"));
  expect(Object.keys(carried)).toHaveLength(1);
  await fireEvent(box(), event("drop"));
  expect(textIn(viewOf(box()))).toBe("// spell");
});

describe("a script that is open in the script editor too", () => {
  it("shows what was just typed on the stage there, also while the core is at a save", async () => {
    const { map, scripts } = await showSpell();
    scripts.open(3);
    await waitFor(() => expect(scripts.text).toBe("// Spell"));
    const goOn = atSave(map);
    typesIn(viewOf(box()), 8, " typed");
    await fireEvent.blur(box());
    await aMoment();
    expect(scripts.text).toBe("// spell typed");
    goOn();
    await waitFor(() => expect(map.asked("setCode")).toEqual([{ id: 3, code: "// spell typed" }]));
  });

  it("shows what was typed there on the stage, also while the core is at a save", async () => {
    const { map, scripts } = await showSpell();
    scripts.open(3);
    await scripts.code();
    const goOn = atSave(map);
    monaco.send(3, "// spell and more");
    await aMoment();
    expect(textIn(viewOf(box()))).toBe("// spell and more");
    goOn();
  });

  it("shows it also when the core had it before the save, and the page was not there", async () => {
    const { map, scripts, subject } = await showSpell();
    scripts.open(3);
    await scripts.code();
    cleanup();
    monaco.send(3, "// spell and more");
    await aMoment();
    const goOn = atSave(map);
    showPage(subject.page);
    await onStage("Spell");
    expect(textIn(viewOf(box()))).toBe("// spell and more");
    goOn();
  });

  it("does so for the map's own script", async () => {
    const { map, scripts } = await showTriggers();
    scripts.open(0);
    await scripts.code();
    const script = await screen.findByRole("textbox", { name: "Script" });
    const goOn = atSave(map);
    monaco.send(0, "// there");
    await aMoment();
    expect(textIn(viewOf(script))).toBe("// there");
    typesIn(viewOf(script), 0, "// here\n");
    await fireEvent.blur(script);
    expect(scripts.text).toBe("// here\n// there");
    goOn();
    await waitFor(() =>
      expect(map.asked("setHeader")).toEqual([{ code: "// there" }, { code: "// here\n// there" }]),
    );
  });
});
