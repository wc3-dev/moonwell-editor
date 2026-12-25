// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { refused } from "../bridge/testing.ts";
import {
  aMoment,
  at,
  cardNamed,
  cardOf,
  emptyGrid,
  grid,
  pickFromMenu,
  placed,
  placeOf,
  press,
  rowOf,
  send,
  showGrid,
  start,
  titleOf,
  viewOf,
  wheel,
} from "./testing.ts";

afterEach(cleanup);

const isSelected = async (name: string) =>
  expect((await rowOf(name)).getAttribute("aria-selected")).toBe("true");

describe("where the cards stand", () => {
  it("is where they were put", async () => {
    await showGrid();
    expect(placeOf("Spell")).toEqual([380, 40]);
  });

  it("is a column for those never put anywhere, each below the one before", async () => {
    await showGrid(placed.map((card) => ({ ...card, place: null })));
    expect([placeOf("Start"), placeOf("Spell")]).toEqual([
      [0, 0],
      [0, 120],
    ]);
  });

  it("changes with a drag by the title bar, to the grid's lines, and is kept for every card", async () => {
    const { map } = await showGrid();
    await press(titleOf("Spell"), 0, [700, 70], [745, 106]);
    const places = [
      { id: 2, x: 0, y: 0 },
      { id: 3, x: 420, y: 80 },
    ];
    await waitFor(() => expect(map.asked("setPlaces")).toEqual([{ places }]));
    expect(placeOf("Spell")).toEqual([420, 80]);
  });

  it("is as before when the core refuses the drag", async () => {
    const { map } = await showGrid(placed, { setPlaces: () => refused("notThere", "Gone.") });
    await press(titleOf("Spell"), 0, [700, 70], [745, 106]);
    await waitFor(() => expect(map.said).toEqual([{ text: "Gone.", warn: true }]));
    await waitFor(() => expect(placeOf("Spell")).toEqual([380, 40]));
  });

  it("stays for a press that moves a few pixels, and for a drag of anything else on the card", async () => {
    const { map } = await showGrid();
    await press(titleOf("Spell"), 0, [700, 70], [702, 71]);
    // Far enough for a drag, but not to the next of the grid's lines.
    await press(titleOf("Spell"), 0, [700, 70], [706, 74]);
    await press(within(cardNamed("Start")).getByText("Actions"), 0, [300, 200], [347, 233]);
    expect(map.asked("setPlaces")).toEqual([]);
    expect(viewOf()).toEqual({ x: 230, y: 20, scale: 1 });
  });
});

describe("the view", () => {
  it("goes with a left drag on the empty grid, which selects nothing", async () => {
    await showGrid();
    await press(emptyGrid(), 0, [600, 500], [650, 530]);
    expect(viewOf()).toEqual({ x: 280, y: 50, scale: 1 });
    await isSelected("Start");
  });

  it("goes with the middle button, even on a card", async () => {
    const { map } = await showGrid();
    await press(titleOf("Spell"), 1, [700, 70], [740, 70]);
    expect(viewOf()).toEqual({ x: 270, y: 20, scale: 1 });
    expect(map.asked("setPlaces")).toEqual([]);
  });

  it("goes with the right button, which then opens no menu, wherever it is let go", async () => {
    await showGrid();
    await press(emptyGrid(), 2, [600, 500], [660, 520]);
    expect(viewOf()).toEqual({ x: 290, y: 40, scale: 1 });
    const right = (clientX: number) => ({ button: 2, buttons: 2, clientX, clientY: 500 });
    await send("pointerDown", emptyGrid(), right(600));
    await send("mouseDown", emptyGrid(), right(600));
    for (const x of [605, 660]) await send("mouseMove", emptyGrid(), right(x));
    await send("mouseUp", titleOf("Spell"), right(660));
    await send("contextMenu", titleOf("Spell"), right(660));
    await aMoment();
    expect(screen.queryByRole("menuitem")).toBeNull();
  });

  it("zooms with the wheel about the mouse", async () => {
    await showGrid();
    await wheel(emptyGrid(), -100, [430, 70]);
    const { x, y, scale } = viewOf();
    expect(scale).toBeGreaterThan(1);
    expect(x).toBeCloseTo(430 - 200 * scale);
    expect(y).toBeCloseTo(70 - 50 * scale);
  });

  it("stays when the wheel turns over a box that is typed in", async () => {
    const note = at(cardOf(4, "Note", { kind: "comment", description: "Hello" }), 0, 200);
    await showGrid([...placed, note]);
    const box = within(cardNamed("Note")).getByRole("textbox");
    box.focus();
    await wheel(box, -100, [300, 260]);
    expect(viewOf().scale).toBe(1);
  });

  it("shows every card with Fit", async () => {
    await showGrid();
    await press(emptyGrid(), 0, [600, 500], [650, 530]);
    await fireEvent.click(screen.getByRole("button", { name: "Fit" }));
    await waitFor(() => expect(viewOf()).toEqual({ x: 20, y: 20, scale: 1 }));
  });

  it("brings a card into view that is picked in the tree", async () => {
    await showGrid();
    await fireEvent.click(await rowOf("Spell"));
    await waitFor(() => expect(viewOf()).toEqual({ x: -150, y: -20, scale: 1 }));
  });

  it("is as it was left when the category shows again", async () => {
    await showGrid();
    await press(emptyGrid(), 0, [600, 500], [650, 530]);
    await fireEvent.click(await rowOf("Old"));
    await waitFor(() => expect(viewOf()).toEqual({ x: 20, y: 20, scale: 1 }));
    screen.getByText("Nothing here yet. Right-click the grid to add something.");
    await fireEvent.click(await rowOf("Setup"));
    await waitFor(() => expect(viewOf()).toEqual({ x: 280, y: 50, scale: 1 }));
  });

  it("shows a card's name large from far out, but not while it is typed", async () => {
    const { command } = await showGrid();
    for (let notch = 0; notch < 10; notch++) await wheel(emptyGrid(), 100, [400, 300]);
    expect(viewOf().scale).toBeLessThan(0.45);
    expect(within(grid()).getAllByText("Spell")).toHaveLength(2);
    await fireEvent.pointerDown(cardNamed("Spell"));
    command("rename").run();
    await screen.findByRole("textbox", { name: "Name" });
    await waitFor(() => expect(viewOf().scale).toBe(0.85));
  });
});

describe("selecting and opening", () => {
  it("a click on the empty grid lets go of the card", async () => {
    await showGrid();
    await press(emptyGrid(), 0, [600, 500]);
    await waitFor(() => isSelected("Setup"));
  });

  it("a double click on a script's title bar opens it, and does not zoom", async () => {
    const { scripts } = await showGrid();
    await send("dblClick", titleOf("Spell"), { clientX: 700, clientY: 70 });
    expect(scripts.shown?.id).toBe(3);
    expect(viewOf().scale).toBe(1);
  });

  it("a double click on a category's opens its grid", async () => {
    const inner = { ...at(cardOf(6, "Other"), 0, 0), kind: "category" as const, trigger: null };
    const { map } = await showGrid([start, { ...inner, count: 2 }]);
    within(cardNamed("Other")).getByText("2 items · Double-click to open");
    await send("dblClick", titleOf("Other"), {});
    await waitFor(() => expect(map.asked("cards").at(-1)).toEqual({ category: 6 }));
    await isSelected("Other");
  });

  it("Backspace leaves a card be", async () => {
    const { map } = await showGrid();
    await press(titleOf("Start"), 0, [300, 30]);
    await fireEvent.keyDown(document.body, { key: "Backspace", code: "Backspace" });
    await aMoment();
    cardNamed("Start");
    expect(map.asked("delete")).toEqual([]);
  });
});

describe("the menus", () => {
  it("of the empty grid makes things in the category", async () => {
    const { map } = await showGrid();
    await press(emptyGrid(), 2, [600, 500]);
    await pickFromMenu("New Custom Script");
    await waitFor(() => expect(map.asked("add")).toEqual([{ kind: "script", parent: 1 }]));
  });
});
