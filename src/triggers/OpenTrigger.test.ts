// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { CardView } from "../bridge/index.ts";
import { answered } from "../bridge/testing.ts";
import type { Place } from "../controls/index.ts";
import { sendTyped } from "../controls/index.ts";
import { itemOf } from "../scripts/testing.ts";
import { History } from "../shell/history.svelte.ts";
import {
  aMoment,
  blockOf,
  cardNamed,
  cardOf,
  catalogOf,
  drag,
  entryOf,
  functionOf,
  items,
  parameterOf,
  pickFromMenu,
  rowOf,
  showCards,
  showPanels,
  spell,
} from "./testing.ts";

showPanels();
const scrolled = vi.fn();

beforeEach(() => {
  Element.prototype.scrollIntoView = scrolled;
});
afterEach(() => {
  cleanup();
  scrolled.mockClear();
});

const branches = functionOf("1", "If Then Else", {
  category: "TC_NOTHING",
  blocks: [
    blockOf(0, "Then - Actions", [functionOf("1/c0", "Kill Unit")]),
    blockOf(1, "Else - Actions", []),
  ],
});
const start = cardOf(2, "Start", {
  description: "Begins",
  events: [functionOf("e0", "Map Initialization", { kind: "event", category: "TC_NOTHING" })],
  actions: [functionOf("0", "Create Unit", { parameters: [parameterOf("0/0")] }), branches],
});
const next = cardOf(8, "Next", { actions: [functionOf("0", "Do Nothing")] });

/** The page on the grid with two triggers and a script, the first of them selected in the tree. */
async function showThem(cards: CardView[] = [start, next, spell]) {
  const page = await showCards({
    catalog: () => answered(catalogOf(entryOf("KillUnit", { often: 0 }))),
    cards: ({ category }: { category: number }) => answered(category === 1 ? cards : []),
  });
  page.map.tree = {
    ...page.map.tree,
    items: [...items.slice(0, 3), itemOf(8, 1, "trigger", "Next"), ...items.slice(3)],
  };
  page.map.change();
  await rowOf("Next");
  return page;
}

/** The same, with the first trigger opened from its row. */
async function showOpened(cards?: CardView[]) {
  const page = await showThem(cards);
  await fireEvent.dblClick(await rowOf("Start"));
  await opened("Start");
  return page;
}

/** The stage once a trigger has all of it. */
const opened = (name: string) => screen.findByRole("heading", { name });
const list = (name: string) => within(screen.getByRole("region", { name }));
const grid = () => screen.queryByRole("application");
const textOf = (element?: Element) => element?.textContent?.replace(/\s+/g, " ").trim();

describe("a trigger has the whole stage", () => {
  it("after a double click on its row, with its events, conditions and actions", async () => {
    await showOpened();
    expect(grid()).toBeNull();
    expect(textOf(list("Events").getByRole("group"))).toBe("Map Initialization");
    expect(list("Conditions").queryByRole("group")).toBeNull();
    const lines = list("Actions").getAllByRole("group");
    expect(lines.map((line) => line.getAttribute("aria-label"))).toEqual([
      "Create Unit",
      "If Then Else",
      "Kill Unit",
    ]);
    expect(textOf(lines[0])).toBe("Unit - Create Unit Unit");
    expect(screen.getByRole("textbox", { name: "Comment" })).toHaveProperty("value", "Begins");
  });

  it("after a double click anywhere on its card, but for its buttons and boxes", async () => {
    await showThem();
    const card = within(cardNamed("Start"));
    await fireEvent.dblClick(card.getByRole("button", { name: "Enabled" }));
    await fireEvent.dblClick(card.getByRole("textbox", { name: "Comment" }));
    expect(grid()).not.toBeNull();
    await fireEvent.dblClick(card.getByText("Kill Unit", { selector: "span" }));
    await opened("Start");
    expect(grid()).toBeNull();
  });

  it("with its card's button, its menu, and Enter in the tree", async () => {
    await showThem();
    const back = () => fireEvent.click(screen.getByRole("button", { name: "Back to Setup" }));
    await fireEvent.click(within(cardNamed("Start")).getByRole("button", { name: "Open" }));
    await opened("Start");
    await back();
    await fireEvent.contextMenu(await rowOf("Start"));
    await pickFromMenu("Open");
    await opened("Start");
    await back();
    await fireEvent.keyDown(screen.getByRole("tree"), { key: "Enter" });
    await opened("Start");
  });

  it("until Esc, which first lets go of the line that is written", async () => {
    await showOpened();
    await fireEvent.click(list("Conditions").getByRole("button", { name: "New Condition" }));
    await fireEvent.keyDown(await screen.findByRole("combobox"), { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("combobox")).toBeNull());
    expect(grid()).toBeNull();
    await fireEvent.keyDown(window, { key: "Escape" });
    expect(grid()).not.toBeNull();
    expect((await rowOf("Start")).getAttribute("aria-selected")).toBe("true");
  });

  it("and another one that is selected gets it, but for anything else the grid is back", async () => {
    await showOpened();
    await fireEvent.click(await rowOf("Next"));
    await opened("Next");
    await fireEvent.click(await rowOf("Note"));
    expect(grid()).not.toBeNull();
    await fireEvent.click(await rowOf("Next"));
    expect(grid()).not.toBeNull();
  });

  it("no more once it is deleted, nor does the next one that is selected", async () => {
    const { map } = await showOpened();
    map.tree = { ...map.tree, items: map.tree.items.filter(({ id }) => id !== 2) };
    map.change();
    await waitFor(() => expect(grid()).not.toBeNull());
    await fireEvent.click(await rowOf("Next"));
    expect(grid()).not.toBeNull();
  });

  it("as a place that back goes from to the grid, and forward to again", async () => {
    const places: Place[] = [];
    const { map } = await showThem();
    map.shell.visit = (place) => places.push(place);
    await fireEvent.dblClick(await rowOf("Start"));
    await opened("Start");
    await fireEvent.click(screen.getByRole("button", { name: "Back to Setup" }));
    expect(places.map((place) => place.name())).toEqual(["Start", "Setup"]);
    await places[0]?.show();
    await opened("Start");
    await places[1]?.show();
    await waitFor(() => expect(grid()).not.toBeNull());
    expect((await rowOf("Start")).getAttribute("aria-selected")).toBe("true");
  });
});

describe("a place that has gone", () => {
  /** The page with its places in the history, the next trigger opened from its category, and what goes back. */
  async function showNext() {
    const history = new History();
    const { map } = await showThem();
    map.shell.visit = (place) => history.visit({ place, subject: undefined });
    await fireEvent.click(await rowOf("Setup"));
    await fireEvent.dblClick(await rowOf("Next"));
    await opened("Next");
    const back = async () => {
      await history.move(-1)?.place.show();
      await aMoment();
    };
    const deleted = async () => {
      map.change({ items });
      await waitFor(() => expect(screen.queryByRole("treeitem", { name: "Next" })).toBeNull());
    };
    return { history, back, deleted };
  }
  const isSelected = async (name: string) =>
    expect((await rowOf(name)).getAttribute("aria-selected")).toBe("true");

  it("is passed by back", async () => {
    const { back, deleted } = await showNext();
    await fireEvent.click(await rowOf("Other"));
    await deleted();
    await back();
    await isSelected("Setup");
  });

  it("is left for what was around it, which back does not go to again", async () => {
    const { history, deleted } = await showNext();
    await deleted();
    await isSelected("Setup");
    expect([history.behind, history.ahead]).toEqual([[], []]);
  });
});

describe("the trigger opened", () => {
  it("has switches, and a comment that is sent for it though another is selected", async () => {
    const { map } = await showOpened();
    await fireEvent.click(screen.getByRole("checkbox", { name: "Initially on" }));
    const box = screen.getByRole("textbox", { name: "Comment" });
    await fireEvent.input(box, { target: { value: "Ends" } });
    await fireEvent.click(await rowOf("Next"));
    await opened("Next");
    sendTyped();
    expect(map.asked("setOptions")).toEqual([
      { id: 2, options: { initiallyOn: false } },
      { id: 2, options: { description: "Ends" } },
    ]);
  });

  it("is renamed with F2 in its heading", async () => {
    const { map, command } = await showOpened();
    await fireEvent.pointerDown(screen.getByRole("heading", { name: "Start" }));
    command("rename").run();
    const box = await screen.findByRole("textbox", { name: "Name" });
    await fireEvent.input(box, { target: { value: "Begin" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(map.asked("rename")).toEqual([{ id: 2, name: "Begin" }]));
  });

  it("opens a value in its line", async () => {
    await showOpened();
    await fireEvent.click(list("Actions").getByRole("button", { name: "Unit" }));
    await list("Actions").findByRole("combobox", { name: "Unit" });
    expect(grid()).toBeNull();
  });

  it("asks for another function in place of a line that is double clicked", async () => {
    await showOpened();
    await fireEvent.dblClick(list("Actions").getByText("Create Unit", { exact: false }));
    await list("Actions").findByRole("combobox", { name: "Change function" });
    expect(list("Actions").queryByRole("group", { name: "Create Unit" })).toBeNull();
  });

  it("closes a block, as it is on the card then", async () => {
    await showOpened();
    await fireEvent.click(list("Actions").getByRole("button", { name: "Then - Actions" }));
    expect(list("Actions").queryByRole("group", { name: "Kill Unit" })).toBeNull();
    await fireEvent.click(screen.getByRole("button", { name: "Back to Setup" }));
    expect(within(cardNamed("Start")).queryByRole("group", { name: "Kill Unit" })).toBeNull();
  });

  it("takes a function that is dragged, also into a block", async () => {
    const { map } = await showOpened();
    const line = (name: string) => list("Actions").getByRole("group", { name });
    const grip = line("Create Unit").querySelector("[draggable]") as Element;
    await drag(grip, "dragstart");
    const block = list("Actions").getByRole("button", { name: "Else - Actions" })
      .parentElement as Element;
    await drag(block, "dragover");
    await drag(block, "drop");
    const place = { parent: "1", branch: 1 };
    await waitFor(() =>
      expect(map.asked("moveFunction")).toEqual([{ trigger: 2, path: "0", target: 2, place }]),
    );
  });

  it("brings what was added into view", async () => {
    let shown = [start];
    const { map } = await showThem();
    map.answers.cards = ({ category }: { category: number }) =>
      answered(category === 1 ? shown : []);
    map.answers.addFunction = () => {
      shown = [
        cardOf(2, "Start", {
          actions: [...(start.trigger?.actions ?? []), functionOf("2", "Kill Unit")],
        }),
      ];
      return answered("2");
    };
    await fireEvent.dblClick(await rowOf("Start"));
    await opened("Start");
    scrolled.mockClear();
    await fireEvent.click(
      list("Actions").getAllByRole("button", { name: "New Action" }).at(-1) as Element,
    );
    await fireEvent.click(await screen.findByRole("option", { name: "KillUnit" }));
    const names = () =>
      scrolled.mock.contexts.map((each) => (each as Element).getAttribute("aria-label"));
    await waitFor(() => expect(names()).toContain("Kill Unit"));
  });
});

describe("the keys in the trigger opened", () => {
  const lines = () => screen.getByRole("group", { name: "Lines" });
  const press = (key: string, more = {}) => fireEvent.keyDown(lines(), { key, ...more });
  const box = () => screen.findByRole<HTMLInputElement>("combobox");
  /** Goes down to a line, by its place. */
  const goTo = async (at: number) => {
    for (let index = 0; index <= at; index++) await press("ArrowDown");
  };

  it("go along its lines, and Tab into the values of one, or of the next that has some", async () => {
    await showOpened();
    await goTo(0);
    await press("Tab");
    expect((await box()).getAttribute("aria-label")).toBe("Unit");
    await fireEvent.keyDown(await box(), { key: "Escape" });
    await waitFor(() => expect(document.activeElement).toBe(lines()));
  });

  it("begin a line under one with Enter, or with what is typed, which is in it", async () => {
    const { map } = await showOpened();
    await goTo(1);
    await press("Enter");
    expect((await box()).value).toBe("");
    await fireEvent.keyDown(await box(), { key: "Escape" });
    await waitFor(() => expect(document.activeElement).toBe(lines()));
    await press("k");
    expect((await box()).value).toBe("k");
    // It may change the line, or be a new one after it.
    const place = { parent: null, branch: 0, before: "1" };
    await waitFor(() =>
      expect(map.asked("meanings").at(-1)).toMatchObject({ line: "k", changes: "0", place }),
    );
  });

  it("move a line with Alt within its list, and delete it", async () => {
    const { map } = await showOpened();
    await goTo(1);
    await press("ArrowUp", { altKey: true });
    await press("ArrowDown", { altKey: true });
    const place = { parent: null, branch: 0 };
    await waitFor(() =>
      expect(map.asked("moveFunction")).toEqual([{ trigger: 2, path: "0", target: 2, place }]),
    );
    await press("Delete");
    await waitFor(() => expect(map.asked("deleteFunction")).toEqual([{ trigger: 2, path: "0" }]));
  });
});
