/**
 * For the tests of the trigger page: the page over a core with a few triggers, and functions, parameters and cards, of which a
 * test gives only what it cares about.
 */
import { createEvent, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { expect } from "vitest";
import type {
  BlockView,
  CardMove,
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
import { ScriptEditor, SharedCode } from "../scripts/index.ts";
import { type Answers, FakeTriggers, itemOf, triggerOf } from "../scripts/testing.ts";
import { triggers } from "./index.ts";

export { functionOf, parameterOf };

export function blockOf(branch: number, title: string, functions: FunctionView[]): BlockView {
  return { branch, title, kind: "action", functions };
}

/** The card of a trigger, a script or a comment. */
export function cardOf(id: number, name: string, more: Partial<TriggerView> = {}): CardView {
  const trigger = triggerOf(id, { name, ...more });
  const place = { x: 0, y: 0, folded: false };
  return { id, kind: trigger.kind, name, place, trigger, variable: null, count: 0 };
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

/** The cards of its first category; the others have none. */
export const cards = [
  cardOf(2, "Start", { actions: [functionOf("0", "Create Unit"), functionOf("1", "Kill Unit")] }),
  cardOf(3, "Spell", { kind: "custom", code: "// spell" }),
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
  globalThis.DOMMatrixReadOnly = class {
    readonly m22: number;

    constructor(transform = "") {
      this.m22 = Number(/scale\(([\d.]+)\)/.exec(transform)?.[1] ?? 1);
    }
  } as unknown as typeof DOMMatrixReadOnly;
  window.matchMedia = (media) =>
    ({ matches: false, media, addEventListener() {}, removeEventListener() {} }) as never;
  Element.prototype.setPointerCapture = () => {};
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
  const scripts = new ScriptEditor(map.shell, new SharedCode());
  const subject = triggers(map.shell, new ObjectLists(map.shell), scripts);
  showPage(subject.page);
  await screen.findByRole("treeitem", { name: "Map Script" });
  const command = (id: string) => subject.commands.find((each) => each.id === id) as Command;
  return { map, scripts, subject, command };
}

export const rowOf = (name: string) => screen.findByRole("treeitem", { name });

/** The page with its first category's cards, one of which is selected in the tree. */
export async function showCards(answers: Answers = {}, tree: Partial<TriggerTree> = {}) {
  const shown = await showTriggers(answers, tree);
  await fireEvent.click(await rowOf("Start"));
  await screen.findByRole("group", { name: "Start" });
  return shown;
}

/** Picks an entry of the menu that is open. */
export async function pickFromMenu(name: string | RegExp): Promise<void> {
  await fireEvent.click(await screen.findByRole("menuitem", { name }));
}

/** A moment, for what is not to happen. */
export const aMoment = () => new Promise((resolve) => setTimeout(resolve, 20));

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

export type Point = [number, number];

export const [start, spell] = cards as [CardView, CardView];

/** A card at a place. */
export const at = (card: CardView, x: number, y: number): CardView => ({
  ...card,
  place: { x, y, folded: false },
});

/** Two cards beside each other. */
export const placed = [at(start, 0, 0), at(spell, 380, 40)];

export const cardNamed = (name: string) => screen.getByRole("group", { name });
export const titleOf = (name: string) => within(cardNamed(name)).getByText(name);
export const grid = () => screen.getByRole("application");
export const emptyGrid = () => grid().querySelector(".svelte-flow__pane") as Element;

/** The grid with some cards of its first category, and Start, which is selected in the tree, at the top middle. */
export async function showGrid(shown = placed, answers: Answers = {}) {
  let kept = shown;
  const page = await showCards({
    cards: ({ category }: { category: number }) => answered(category === 1 ? kept : []),
    setPlaces: ({ places }: { places: CardMove[] }) => {
      kept = kept.map((card, index) => at(card, places[index]?.x ?? 0, places[index]?.y ?? 0));
      return answered();
    },
    ...answers,
  });
  await waitFor(() => expect(viewOf()).toEqual({ x: 230, y: 20, scale: 1 }));
  return page;
}

/**
 * Sends an event with the window as its view, where a drag goes on. jsdom refuses Vitest's window among the event's options,
 * so the view is set after.
 */
export function send(
  name: keyof typeof createEvent,
  target: Element,
  options: Record<string, unknown>,
): Promise<boolean> {
  const event = createEvent[name](target, { bubbles: true, cancelable: true, ...options });
  Object.defineProperty(event, "view", { value: window });
  return fireEvent(target, event);
}

/**
 * A press of `button` at `from`, moved to `to` and let go, with the events a browser sends for it, and a moment after. The
 * mouse moves 5 pixels first, as a real one passes a drag's threshold a pixel or two at a time.
 */
export async function press(target: Element, button: number, from: Point, to: Point = from) {
  const at = ([clientX, clientY]: Point, held = true) => ({
    button,
    buttons: held ? [1, 4, 2][button] : 0,
    clientX,
    clientY,
    pointerId: 1,
  });
  await send("pointerDown", target, at(from));
  await send("mouseDown", target, at(from));
  const length = Math.hypot(to[0] - from[0], to[1] - from[1]);
  if (length > 0) {
    const along = (part: number): Point => [
      from[0] + (to[0] - from[0]) * part,
      from[1] + (to[1] - from[1]) * part,
    ];
    for (const point of [along(Math.min(1, 5 / length)), along(0.5), to]) {
      await send("pointerMove", target, at(point));
      await send("mouseMove", target, at(point));
    }
  }
  await send("pointerUp", target, at(to, false));
  await send("mouseUp", target, at(to, false));
  if (button === 0) await send("click", target, at(to, false));
  if (button === 2) await send("contextMenu", target, at(to, false));
  // A pan swallows clicks until its timer clears. A person's next click comes later.
  await aMoment();
}

export const wheel = (target: Element, deltaY: number, [clientX, clientY]: Point) =>
  send("wheel", target, { deltaY, clientX, clientY });

/** Where the grid's origin is on screen, and its scale. */
export function viewOf(): { x: number; y: number; scale: number } {
  for (const { style } of grid().querySelectorAll<HTMLElement>("*")) {
    const found = /translate\((-?[\d.]+)px, (-?[\d.]+)px\) scale\(([\d.]+)\)/.exec(style.transform);
    if (found) return { x: Number(found[1]), y: Number(found[2]), scale: Number(found[3]) };
  }
  throw new Error("The grid shows no view.");
}

/** Where a card stands on the grid. */
export function placeOf(name: string): Point {
  let element: HTMLElement | null = cardNamed(name);
  for (; element; element = element.parentElement) {
    const found = /^translate\((-?[\d.]+)px, (-?[\d.]+)px\)$/.exec(element.style.transform);
    if (found) return [Number(found[1]), Number(found[2])];
  }
  throw new Error(`${name} has no place.`);
}
