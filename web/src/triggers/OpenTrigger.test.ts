// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { CardView } from "../bridge/index.ts";
import { answered } from "../bridge/testing.ts";
import type { Place } from "../controls/index.ts";
import { sendTyped } from "../controls/index.ts";
import { itemOf } from "../scripts/testing.ts";
import {
  aMoment,
  blockOf,
  cardOf,
  catalogOf,
  drag,
  entryOf,
  functionOf,
  items,
  onStage,
  parameterOf,
  rowOf,
  showPanels,
  showStart,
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

/** The page with two triggers and a script, the first of them on the stage. */
async function showThem(cards: CardView[] = [start, next, spell]) {
  const page = await showStart({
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

const list = (name: string) => within(screen.getByRole("region", { name }));
const textOf = (element?: Element) => element?.textContent?.replace(/\s+/g, " ").trim();

describe("a trigger that is selected", () => {
  it("has the whole stage, with its events, conditions and actions", async () => {
    await showThem();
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

  it("leaves the keys to the tree that it was selected in", async () => {
    await showThem();
    const tree = screen.getByRole("tree");
    expect(document.activeElement).toBe(tree);
    await fireEvent.keyDown(tree, { key: "ArrowDown" });
    await onStage("Next");
    expect(document.activeElement).toBe(tree);
  });

  it("is there still after Esc, which lets go of the line that is written", async () => {
    await showThem();
    await fireEvent.click(list("Conditions").getByRole("button", { name: "New Condition" }));
    await fireEvent.keyDown(await screen.findByRole("combobox"), { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("combobox")).toBeNull());
    await fireEvent.keyDown(window, { key: "Escape" });
    await onStage("Start");
  });

  it("is a place to go back to, as is a category", async () => {
    const places: Place[] = [];
    const { map } = await showThem();
    map.shell.visit = (place) => places.push(place);
    await fireEvent.click(await rowOf("Next"));
    await fireEvent.click(await rowOf("Setup"));
    expect(places.map((place) => place.name())).toEqual(["Next", "Setup"]);
    await places[0]?.show();
    await onStage("Next");
    await places[1]?.show();
    await onStage("Setup");
    expect((await rowOf("Setup")).getAttribute("aria-selected")).toBe("true");
  });

  it("shows until the next one is there", async () => {
    const { map } = await showThem();
    const { core } = map;
    const send = core.send.bind(core);
    const waiting: string[] = [];
    core.send = (text) => void waiting.push(text);
    await fireEvent.click(await rowOf("Old"));
    await aMoment();
    await onStage("Start");
    map.answers.cards = () => answered([cardOf(7, "Old")]);
    core.send = send;
    for (const text of waiting) send(text);
    await onStage("Old");
  });
});

describe("a place that has gone", () => {
  /** The next trigger selected after its category, what deletes it, and the places visited, each with whether it is there. */
  async function showNext() {
    const { map } = await showThem();
    const visit = vi.spyOn(map.shell, "visit");
    await fireEvent.click(await rowOf("Setup"));
    await fireEvent.click(await rowOf("Next"));
    await onStage("Next");
    const deleted = async () => {
      map.change({ items });
      await waitFor(() => expect(screen.queryByRole("treeitem", { name: "Next" })).toBeNull());
    };
    const visited = () => visit.mock.calls.map(([place]) => [place.name(), place.there?.()]);
    return { visited, deleted };
  }

  it("says so, for back to pass it", async () => {
    const { visited, deleted } = await showNext();
    await fireEvent.click(await rowOf("Other"));
    await deleted();
    expect(visited().slice(-3)).toEqual([
      ["Setup", true],
      ["Next", false],
      ["Other", true],
    ]);
  });

  it("is left for what was around it, which is a place too", async () => {
    const { visited, deleted } = await showNext();
    await deleted();
    expect((await rowOf("Setup")).getAttribute("aria-selected")).toBe("true");
    expect(visited().slice(-3)).toEqual([
      ["Setup", true],
      ["Next", false],
      ["Setup", true],
    ]);
  });
});

describe("the trigger on the stage", () => {
  it("has switches, and a comment that is sent for it though another is selected", async () => {
    const { map } = await showThem();
    await fireEvent.click(screen.getByRole("checkbox", { name: "Initially on" }));
    const box = screen.getByRole("textbox", { name: "Comment" });
    await fireEvent.input(box, { target: { value: "Ends" } });
    await fireEvent.click(await rowOf("Next"));
    await onStage("Next");
    sendTyped();
    expect(map.asked("setOptions")).toEqual([
      { id: 2, options: { initiallyOn: false } },
      { id: 2, options: { description: "Ends" } },
    ]);
  });

  it("is renamed with F2 in its heading", async () => {
    const { map, command } = await showThem();
    await fireEvent.pointerDown(screen.getByRole("heading", { name: "Start" }));
    command("rename").run();
    const box = await screen.findByRole("textbox", { name: "Name" });
    await fireEvent.input(box, { target: { value: "Begin" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(map.asked("rename")).toEqual([{ id: 2, name: "Begin" }]));
  });

  it("opens a value in its line", async () => {
    await showThem();
    await fireEvent.click(list("Actions").getByRole("button", { name: "Unit" }));
    await list("Actions").findByRole("combobox", { name: "Unit" });
  });

  it("asks for another function in place of a line that is double clicked", async () => {
    await showThem();
    await fireEvent.dblClick(list("Actions").getByText("Create Unit", { exact: false }));
    await list("Actions").findByRole("combobox", { name: "Change function" });
    expect(list("Actions").queryByRole("group", { name: "Create Unit" })).toBeNull();
  });

  it("closes a block, also for when it is selected again", async () => {
    await showThem();
    await fireEvent.click(list("Actions").getByRole("button", { name: "Then - Actions" }));
    expect(list("Actions").queryByRole("group", { name: "Kill Unit" })).toBeNull();
    await fireEvent.click(await rowOf("Next"));
    await onStage("Next");
    await fireEvent.click(await rowOf("Start"));
    await onStage("Start");
    expect(list("Actions").queryByRole("group", { name: "Kill Unit" })).toBeNull();
  });

  it("takes a function that is dragged, also into a block", async () => {
    const { map } = await showThem();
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

describe("the keys in the trigger", () => {
  const lines = () => screen.getByRole("group", { name: "Lines" });
  const press = (key: string, more = {}) => fireEvent.keyDown(lines(), { key, ...more });
  const box = () => screen.findByRole<HTMLInputElement>("combobox");
  /** Goes down to a line, by its place. */
  const goTo = async (at: number) => {
    for (let index = 0; index <= at; index++) await press("ArrowDown");
  };

  it("go along its lines, and Tab into the values of one, or of the next that has some", async () => {
    await showThem();
    await goTo(0);
    await press("Tab");
    expect((await box()).getAttribute("aria-label")).toBe("Unit");
    await fireEvent.keyDown(await box(), { key: "Escape" });
    await waitFor(() => expect(document.activeElement).toBe(lines()));
  });

  it("begin a line under one with Enter, or with what is typed, which is in it", async () => {
    const { map } = await showThem();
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
    const { map } = await showThem();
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

  it("go on after what a deleted line has in it", async () => {
    const loop = functionOf("1", "Loop", {
      blocks: [blockOf(0, "Loop - Actions", [functionOf("1/c0", "Inner")])],
    });
    const actions = [functionOf("0", "One"), loop, functionOf("2", "Last")];
    const { map } = await showThem([cardOf(2, "Start", { actions }), next, spell]);
    await goTo(1);
    await press("Delete");
    await press("Delete");
    const deleted = [
      { trigger: 2, path: "1" },
      { trigger: 2, path: "2" },
    ];
    await waitFor(() => expect(map.asked("deleteFunction")).toEqual(deleted));
  });
});
