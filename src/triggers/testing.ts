/**
 * For the tests of the trigger page: the page over a core with a few triggers, and functions and parameters, of which a
 * test gives only what it cares about.
 */
import { fireEvent, screen, waitFor } from "@testing-library/svelte";
import { expect } from "vitest";
import type {
  BlockView,
  CardView,
  CatalogView,
  FunctionChoice,
  FunctionEntry,
  FunctionView,
  Meaning,
  ParameterChoices,
  TriggerTree,
  TriggerView,
} from "../bridge/index.ts";
import { answered } from "../bridge/testing.ts";
import type { Command } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import { functionOf, parameterOf } from "../functions/testing.ts";
import { ObjectLists } from "../lists/index.ts";
import { ScriptEditor } from "../scripts/index.ts";
import { type Answers, FakeCode, FakeTriggers, itemOf, triggerOf } from "../scripts/testing.ts";
import { triggers } from "./index.ts";

export { functionOf, parameterOf };

export function blockOf(branch: number, title: string, functions: FunctionView[]): BlockView {
  return { branch, title, kind: "action", functions };
}

/** What the core has of a trigger, a script or a comment. */
export function cardOf(id: number, name: string, more: Partial<TriggerView> = {}): CardView {
  const trigger = triggerOf(id, { name, ...more });
  return { id, kind: trigger.kind, name, trigger, variable: null, count: 0 };
}

export function entryOf(name: string, more: Partial<FunctionEntry> = {}): FunctionEntry {
  const sentence = [{ text: name, argument: null }];
  const all = {
    kind: "action",
    category: "TC_UNIT",
    title: name,
    sentence,
    hint: "",
    often: null,
  } as const;
  return { name, ...all, ...more };
}

/** What a value can be: nothing at all, but for what the test gives. */
export const choicesOf = (more: Partial<ParameterChoices> = {}): ParameterChoices => ({
  type: "Unit",
  presets: [],
  variables: [],
  functions: [],
  value: false,
  lines: false,
  object: null,
  files: [],
  ready: [],
  clicks: [],
  number: null,
  ...more,
});

/** A function that a value can be, as the core has it. */
export const callOf = (
  name: string,
  text: string,
  reads: string,
  empty = false,
): FunctionChoice => ({ value: name, text, reads, empty });

/** What a few words can mean. */
export const meaningOf = (name: string, more: Partial<Meaning> = {}): Meaning => ({
  kind: "action",
  name,
  title: name,
  category: "TC_UNIT",
  sentence: [{ text: name, said: null }],
  values: [],
  test: null,
  unused: [],
  changes: false,
  ...more,
});

export const catalogOf = (...functions: FunctionEntry[]): CatalogView => ({
  categories: [
    { key: "TC_UNIT", title: "Unit", icon: "", shown: true },
    { key: "TC_NOTHING", title: "General", icon: "", shown: false },
  ],
  functions,
  variableTypes: [
    { key: "integer", title: "Integer", presets: [], value: true, lines: false, object: null },
    { key: "unitcode", title: "Unit-Type", presets: [], value: true, lines: false, object: "unit" },
    { key: "unit", title: "Unit", presets: [], value: false, lines: false, object: null },
    { key: "string", title: "String", presets: [], value: true, lines: true, object: null },
    {
      key: "player",
      title: "Player",
      presets: [
        { value: "Player00", text: "Player 1 (Red)" },
        { value: "Player01", text: "Player 2 (Blue)" },
      ],
      value: false,
      lines: false,
      object: null,
    },
  ],
});

/** The tree the page opens on. */
export const items = [
  itemOf(0, null, "root", "Arena"),
  itemOf(1, 0, "category", "Setup"),
  itemOf(2, 1, "trigger", "Start"),
  itemOf(3, 1, "custom", "Spell"),
  itemOf(4, 1, "comment", "Note"),
  itemOf(5, 1, "variable", "Variable_001"),
  itemOf(6, 0, "category", "Other"),
  itemOf(7, 6, "trigger", "Old"),
];

export const spell = cardOf(3, "Spell", { kind: "custom", code: "// spell" });

/** What the core has of some of its first category; it has nothing of the others. */
export const cards = [
  cardOf(2, "Start", { actions: [functionOf("0", "Create Unit"), functionOf("1", "Kill Unit")] }),
  spell,
];

/** Sizes, which jsdom's pages have none of: every element is `width` by `height`, in a window of 800 by 600. */
export function fakeLayout(width = 340, height = 100): void {
  const sizes = { clientWidth: 800, clientHeight: 600, offsetWidth: width, offsetHeight: height };
  for (const [name, value] of Object.entries(sizes)) {
    Object.defineProperty(HTMLElement.prototype, name, { configurable: true, value });
  }
  globalThis.ResizeObserver = class {
    readonly #report: ResizeObserverCallback;

    constructor(report: ResizeObserverCallback) {
      this.#report = report;
    }

    observe(target: Element): void {
      const contentRect = { width: target.clientWidth, height: target.clientHeight };
      queueMicrotask(() => this.#report([{ target, contentRect } as ResizeObserverEntry], this));
    }

    unobserve(): void {}
    disconnect(): void {}
  };
  window.matchMedia = (media) =>
    ({ matches: false, media, addEventListener() {}, removeEventListener() {} }) as never;
}

/** Has the panels show: one hides while what it is under is out of view, as everything is where nothing has a place. */
export function showPanels(): void {
  const style = document.createElement("style");
  style.textContent = "[data-popup] { visibility: visible !important; }";
  document.head.append(style);
}

/** The page over a core that answers what the test says, once its tree shows. */
export async function showTriggers(answers: Answers = {}, tree: Partial<TriggerTree> = {}) {
  fakeLayout();
  const kill = entryOf("KillUnit", { title: "Unit - Kill Unit" });
  const create = entryOf("CreateUnit", { title: "Unit - Create Unit" });
  const map = new FakeTriggers(items, {
    catalog: () => answered(catalogOf(create, kill)),
    cards: ({ category }: { category: number }) => answered(category === 1 ? cards : []),
    add: () => answered(9),
    addVariable: () => answered(9),
    ...answers,
  });
  map.tree = { ...map.tree, headerComment: "Top", headerCode: "// head", ...tree };
  const code = new FakeCode();
  const scripts = new ScriptEditor(map.shell, code);
  const subject = triggers(map.shell, new ObjectLists(map.shell), scripts);
  showPage(subject.page);
  await screen.findByRole("treeitem", { name: "Map Script" });
  const command = (id: string) => subject.commands.find((each) => each.id === id) as Command;
  return { map, code, scripts, subject, command };
}

/** The heading of an item once the stage shows it. */
export const onStage = (name: string) => screen.findByRole("heading", { name });

export const rowOf = (name: string) => screen.findByRole("treeitem", { name });

/** The box with the script on the stage, once it has a text. */
export async function scriptWith(text: string): Promise<HTMLTextAreaElement> {
  const box = await screen.findByRole<HTMLTextAreaElement>("textbox", { name: "Script" });
  await waitFor(() => expect(box.value).toBe(text));
  return box;
}

/** Types a text in that box in place of the one it has. */
export async function typesIn(box: HTMLTextAreaElement, value: string): Promise<void> {
  await fireEvent.input(box, { target: { value } });
}

/** The page with the first trigger selected in the tree, which the stage shows. */
export async function showStart(answers: Answers = {}, tree: Partial<TriggerTree> = {}) {
  const shown = await showTriggers(answers, tree);
  await fireEvent.click(await rowOf("Start"));
  await onStage("Start");
  return shown;
}

/** Picks an entry of the menu that is open. */
export async function pickFromMenu(name: string | RegExp): Promise<void> {
  await fireEvent.click(await screen.findByRole("menuitem", { name }));
}

/** Has the core get nothing, as while it is at a save, until the function that this gives is called. */
export function holdBack({ core }: FakeTriggers): () => Promise<void> {
  const send = core.send.bind(core);
  const waiting: string[] = [];
  core.send = (text) => void waiting.push(text);
  return async () => {
    core.send = send;
    for (const text of waiting) send(text);
    await aMoment();
  };
}

/** A moment, for what is not to happen. */
export const aMoment = () => new Promise((resolve) => setTimeout(resolve, 20));

/** An ordinary press beside everything, or on something. A panel, which has no size here, counts one at 0, 0 as its own. */
export async function press(on: Element = document.body): Promise<void> {
  await fireEvent.pointerDown(on, { clientX: 700, clientY: 500 });
  if (on instanceof HTMLElement) on.focus();
  await aMoment();
  await fireEvent.pointerUp(on);
  // The browser clicks only what is still there.
  if (on.isConnected) await fireEvent.click(on);
}

/** Types behind what stands in a box, or in place of what is selected in it, as the keys do. */
export async function typeOn(box: HTMLInputElement, text: string): Promise<void> {
  const { selectionStart: from, selectionEnd: to } = box;
  box.setRangeText(text, from ?? box.value.length, to ?? box.value.length, "end");
  await fireEvent.input(box);
}

/** An event of a drag at a height of an element that is `height` tall, as is the one it stands in. */
export async function drag(
  element: Element,
  type: "dragstart" | "dragover" | "drop",
  clientY = 0,
  height = 40,
): Promise<void> {
  for (const each of [element, element.parentElement as Element]) {
    each.getBoundingClientRect = () => new DOMRect(0, 0, 200, height);
  }
  await fireEvent(element, new MouseEvent(type, { bubbles: true, cancelable: true, clientY }));
}

/** A function of the trigger that shows. */
export const functionNamed = (name: string) => screen.getByRole("group", { name });

/** Its line, which it is dragged by. */
export const lineOf = (name: string) =>
  functionNamed(name).querySelector("[data-line]") as HTMLElement;
