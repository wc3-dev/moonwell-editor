// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { FunctionView } from "../bridge/index.ts";
import { answered } from "../bridge/testing.ts";
import {
  aMoment,
  at,
  blockOf,
  cardNamed,
  cardOf,
  cards,
  drag,
  emptyGrid,
  functionOf,
  parameterOf,
  pickFromMenu,
  placed,
  showGrid,
  spell,
  start,
} from "./testing.ts";

afterEach(cleanup);

describe("the menu", () => {
  it("of a script's card has whether it runs as the map starts", async () => {
    const { map } = await showGrid();
    await fireEvent.contextMenu(cardNamed("Spell"));
    await pickFromMenu("Run on map initialization");
    const options = { runOnInit: true };
    await waitFor(() => expect(map.asked("setOptions")).toEqual([{ id: 3, options }]));
  });

  it("of a trigger's card has a box for its comment, with the cursor in it", async () => {
    const { map } = await showGrid();
    expect(within(cardNamed("Start")).queryByRole("textbox")).toBeNull();
    await fireEvent.contextMenu(cardNamed("Start"));
    await pickFromMenu("Comment");
    const box = await within(cardNamed("Start")).findByRole("textbox", { name: "Comment" });
    await waitFor(() => expect(document.activeElement).toBe(box));
    await fireEvent.input(box, { target: { value: "Starts" } });
    await fireEvent.change(box);
    const options = { description: "Starts" };
    await waitFor(() => expect(map.asked("setOptions")).toEqual([{ id: 2, options }]));
  });
});

describe("a card", () => {
  it("has switches for what the trigger is, and a button that opens a script", async () => {
    const { map, scripts } = await showGrid();
    const ofStart = within(cardNamed("Start"));
    expect(ofStart.queryByRole("button", { name: "Open in Script Editor" })).toBeNull();
    await fireEvent.click(ofStart.getByRole("button", { name: "Enabled", pressed: true }));
    await fireEvent.click(ofStart.getByRole("button", { name: "Initially on", pressed: true }));
    await waitFor(() =>
      expect(map.asked("setOptions")).toEqual([
        { id: 2, options: { enabled: false } },
        { id: 2, options: { initiallyOn: false } },
      ]),
    );
    const ofSpell = within(cardNamed("Spell"));
    await fireEvent.click(ofSpell.getByRole("button", { name: "Open in Script Editor" }));
    expect(scripts.shown?.id).toBe(3);
  });

  it("folds to its title bar at once, and the others keep the places they are at", async () => {
    const { map } = await showGrid(cards.map((card) => ({ ...card, place: null })));
    await fireEvent.click(within(cardNamed("Start")).getByRole("button", { name: "Fold" }));
    expect(within(cardNamed("Start")).queryByText("Actions")).toBeNull();
    const places = [
      { id: 2, x: 0, y: 0 },
      { id: 3, x: 0, y: 120 },
    ];
    await waitFor(() => expect(map.asked("setFolded")).toEqual([{ id: 2, folded: true, places }]));
  });

  it("of a variable says its type and what it starts with", async () => {
    const variable = {
      id: 5,
      name: "Count",
      type: "integer",
      typeTitle: "Integer",
      isArray: true,
      size: 4,
      initial: "3",
      initialText: "3",
    };
    const card = { ...at(cardOf(5, "Count"), 380, 0), kind: "variable" as const, trigger: null };
    await showGrid([start, { ...card, variable }]);
    within(cardNamed("Count")).getByText("Integer [4] · 3");
  });

  it("goes with another card's edit without being made anew, so what it shows stays", async () => {
    const { map } = await showGrid();
    const box = within(cardNamed("Spell")).getByRole("textbox", { name: "Script" });
    map.answers.cards = () =>
      answered([
        { ...start, name: "Begin" },
        structuredClone({ ...spell, place: placed[1]?.place }),
      ]);
    map.change();
    await screen.findByRole("group", { name: "Begin" });
    expect(within(cardNamed("Spell")).getByRole("textbox", { name: "Script" })).toBe(box);
  });
});

describe("the functions on a card", () => {
  const unit = parameterOf("0/p0", { text: "Triggering unit", kind: "function", value: "It" });
  const inner = [functionOf("1/c0", "Wait"), functionOf("1/c1", "Leave")];
  const nested = cardOf(2, "Start", {
    conditions: [functionOf("2", "Is Alive", { kind: "condition" })],
    actions: [
      functionOf("0", "Kill", { parameters: [unit] }),
      functionOf("1", "Loop", { blocks: [blockOf(0, "Loop - Actions", inner)] }),
    ],
  });
  const other = cardOf(3, "Spell", { actions: [functionOf("0", "Hide", { enabled: false })] });

  it("say World Editor's sentence, and the title alone for what only holds others", async () => {
    await showGrid([at(nested, 0, 0)]);
    const texts = ["Kill", "Loop"].map((name) => cardNamed(name).textContent?.replaceAll("\n", ""));
    expect(texts[0]?.trim()).toBe("Kill Kill Triggering unit");
    expect(within(cardNamed("Loop")).getAllByText("Loop")).toHaveLength(1);
  });

  it("have a menu that switches them off, deletes them and changes them", async () => {
    const { map } = await showGrid([at(nested, 0, 0), at(other, 380, 0)]);
    await fireEvent.contextMenu(cardNamed("Wait"));
    await pickFromMenu("Disable");
    await fireEvent.contextMenu(cardNamed("Hide"));
    await pickFromMenu("Enable");
    await fireEvent.contextMenu(cardNamed("Kill"));
    await pickFromMenu("Delete");
    await waitFor(() => expect(map.asked("deleteFunction")).toEqual([{ trigger: 2, path: "0" }]));
    expect(map.asked("enableFunction")).toEqual([
      { trigger: 2, path: "1/c0", enabled: false },
      { trigger: 3, path: "0", enabled: true },
    ]);
  });

  it("are pasted after another or into a block, once one of the kind is copied", async () => {
    const { map } = await showGrid([at(nested, 0, 0)]);
    const pasteOf = async (element: Element) => {
      await fireEvent.contextMenu(element);
      return screen.findByRole("menuitem", { name: "Paste" });
    };
    const isOff = (entry: Element) => entry.hasAttribute("data-disabled");
    expect(isOff(await pasteOf(cardNamed("Wait")))).toBe(true);
    await pickFromMenu("Copy");
    await waitFor(() => expect(map.asked("copyFunction")).toEqual([{ trigger: 2, path: "1/c0" }]));
    await aMoment();
    expect(isOff(await pasteOf(cardNamed("Is Alive")))).toBe(true);
    await pasteOf(cardNamed("Wait"));
    await pickFromMenu("Paste");
    await pasteOf(screen.getByRole("button", { name: "Loop - Actions" }));
    await pickFromMenu("Paste");
    await waitFor(() =>
      expect(map.asked("pasteFunction")).toEqual([
        { trigger: 2, place: { parent: "1", branch: 0, index: 1 } },
        { trigger: 2, place: { parent: "1", branch: 0 } },
      ]),
    );
  });

  it("are pasted into a trigger's own list too, which may be empty", async () => {
    const { map } = await showGrid([at(nested, 0, 0), at(cardOf(3, "Bare"), 380, 0)]);
    await fireEvent.contextMenu(cardNamed("Wait"));
    await pickFromMenu("Copy");
    await waitFor(() => expect(map.asked("copyFunction")).toHaveLength(1));
    await aMoment();
    const bare = within(cardNamed("Bare"));
    await fireEvent.contextMenu(bare.getByText("Conditions"));
    const paste = await screen.findByRole("menuitem", { name: "Paste" });
    expect(paste.hasAttribute("data-disabled")).toBe(true);
    await fireEvent.contextMenu(bare.getByText("Actions"));
    await waitFor(() => screen.getByRole("menuitem", { name: "New Action" }));
    await pickFromMenu("Paste");
    await waitFor(() => expect(map.asked("pasteFunction")).toEqual([{ trigger: 3, place: {} }]));
  });

  it("close and open with their block", async () => {
    await showGrid([at(nested, 0, 0)]);
    await fireEvent.click(screen.getByRole("button", { name: "Loop - Actions" }));
    expect(screen.queryByRole("group", { name: "Wait" })).toBeNull();
    await fireEvent.click(screen.getByRole("button", { name: "Loop - Actions" }));
    cardNamed("Wait");
  });

  it("stay closed when others come and go, their card is folded, or they are moved", async () => {
    const loop = (path: string, id: number, name: string, inside: FunctionView[] = []) => {
      const held = [functionOf(`${path}/c0`, `Wait in ${name}`), ...inside];
      return functionOf(path, name, { id, blocks: [blockOf(0, `${name} - Actions`, held)] });
    };
    const holds = (...actions: FunctionView[]) => [at(cardOf(2, "Start", { actions }), 0, 0)];
    const isOpen = (name: string) =>
      screen.getByRole("button", { name: `${name} - Actions` }).ariaExpanded === "true";
    const areOpen = () => ["First", "Second"].map(isOpen);

    const { map } = await showGrid(
      holds(functionOf("0", "Kill"), loop("1", -1, "First"), loop("2", -2, "Second")),
    );
    await fireEvent.click(screen.getByRole("button", { name: "First - Actions" }));
    expect(areOpen()).toEqual([false, true]);
    map.answers.cards = () => answered(holds(loop("0", -1, "First"), loop("1", -2, "Second")));
    map.change();
    await waitFor(() => expect(screen.queryByRole("group", { name: "Kill" })).toBeNull());
    expect(areOpen()).toEqual([false, true]);

    await fireEvent.click(screen.getByRole("button", { name: "Fold" }));
    await fireEvent.click(screen.getByRole("button", { name: "Unfold" }));
    expect(areOpen()).toEqual([false, true]);

    map.answers.cards = () => answered(holds(loop("0", -2, "Second", [loop("0/c1", -1, "First")])));
    map.change();
    await waitFor(() => within(cardNamed("Second")).getByRole("group", { name: "First" }));
    expect(areOpen()).toEqual([false, true]);
  });

  describe("dragged", () => {
    const barOf = (title: string) => within(cardNamed(title)).getAllByText(title)[0] as Element;
    async function drags(title: string, onto: Element, y: number) {
      await drag(barOf(title), "dragstart");
      await drag(onto, "dragover", y);
      await drag(onto, "drop", y);
    }

    it("go next to another, in the list counted without them", async () => {
      const { map } = await showGrid([at(nested, 0, 0)]);
      await drags("Loop", cardNamed("Kill"), 5);
      await drags("Kill", cardNamed("Loop"), 35);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(2));
      const place = { parent: null, branch: 0 };
      expect(map.asked("moveFunction")).toEqual([
        { trigger: 2, path: "1", target: 2, place: { ...place, index: 0 } },
        { trigger: 2, path: "0", target: 2, place: { ...place, index: 1 } },
      ]);
    });

    it("go into a block, last in it, and to another trigger's list", async () => {
      const { map } = await showGrid([at(nested, 0, 0), at(other, 380, 0)]);
      await drags("Kill", screen.getByRole("button", { name: "Loop - Actions" }), 5);
      const actions = within(cardNamed("Spell")).getByRole("region", { name: "Actions" });
      await drags("Wait", actions, 5);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(2));
      expect(map.asked("moveFunction")).toEqual([
        { trigger: 2, path: "0", target: 2, place: { parent: "1", branch: 0 } },
        { trigger: 2, path: "1/c0", target: 3, place: {} },
      ]);
    });

    it("do not go on themselves, into themselves, or where another kind is", async () => {
      const { map } = await showGrid([at(nested, 0, 0)]);
      await drags("Kill", cardNamed("Kill"), 5);
      await drags("Loop", cardNamed("Wait"), 5);
      await drags("Loop", screen.getByRole("button", { name: "Loop - Actions" }), 5);
      await drags("Kill", cardNamed("Is Alive"), 5);
      await aMoment();
      expect(map.asked("moveFunction")).toEqual([]);
    });

    it("light the title of the list they would go in, in one colour, until they leave it", async () => {
      await showGrid([at(nested, 0, 0)]);
      const title = () => screen.getByRole("region", { name: "Actions" }).firstElementChild;
      // With two on one element, the order the CSS comes in would choose.
      const colours = () => title()?.className.match(/\btext-(normal|soft|muted|faint)\b/g);
      expect(colours()).toEqual(["text-muted"]);
      await drag(barOf("Kill"), "dragstart");
      await drag(screen.getByRole("region", { name: "Actions" }), "dragover");
      expect(colours()).toEqual(["text-normal"]);
      await drag(emptyGrid(), "dragover");
      expect(colours()).toEqual(["text-muted"]);
    });
  });
});
