// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { FunctionPlace, FunctionView } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import type { FakeTriggers } from "../scripts/testing.ts";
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
    await fireEvent.blur(box);
    const options = { description: "Starts" };
    await waitFor(() => expect(map.asked("setOptions")).toEqual([{ id: 2, options }]));
  });

  it("of a trigger's card has the cursor in the box for its comment, also when that shows already", async () => {
    await showGrid([at(cardOf(2, "Start", { description: "Told" }), 0, 0)]);
    for (let times = 0; times < 2; times++) {
      await fireEvent.contextMenu(cardNamed("Start"));
      await pickFromMenu("Comment");
      const box = within(cardNamed("Start")).getByRole("textbox", { name: "Comment" });
      await waitFor(() => expect(document.activeElement).toBe(box));
      box.blur();
    }
  });

  it("of a folded card unfolds it for its comment", async () => {
    const place = { x: 0, y: 0, folded: true };
    const { map } = await showGrid([{ ...start, place }]);
    await fireEvent.contextMenu(cardNamed("Start"));
    await pickFromMenu("Comment");
    const box = await within(cardNamed("Start")).findByRole("textbox", { name: "Comment" });
    await waitFor(() => expect(document.activeElement).toBe(box));
    const places = [{ id: 2, x: 0, y: 0 }];
    expect(map.asked("setFolded")).toEqual([{ id: 2, folded: false, places }]);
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
      typed: "3",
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
  /** A trigger with functions of these names, in a core that finds each by its number, as the real one does. */
  async function showNames(...names: string[]) {
    const pathOf = (name: string) => `#${name.charCodeAt(0)}`;
    const placeOf = (path?: string | null) => names.findIndex((name) => pathOf(name) === path);
    const actions = () =>
      names.map((name) => functionOf(pathOf(name), name, { id: name.charCodeAt(0) }));
    const { map } = await showGrid([start], {
      cards: () => answered([at(cardOf(2, "Start", { actions: actions() }), 0, 0)]),
      deleteFunction: ({ path }: { path: string }) => {
        if (placeOf(path) < 0) return refused("notThere", "Gone.");
        names.splice(placeOf(path), 1);
        return answered();
      },
      moveFunction: ({ path, place }: { path: string; place: FunctionPlace }) => {
        const [moved = ""] = names.splice(placeOf(path), 1);
        names.splice(place.before ? placeOf(place.before) : names.length, 0, moved);
        return answered();
      },
    });
    return { map, names };
  }

  /** What is sent meanwhile waits, as while the core is at a save, and is done in its order after it. */
  async function duringSave(map: FakeTriggers, act: () => Promise<void>): Promise<void> {
    const { core } = map;
    const send = core.send.bind(core);
    const waiting: string[] = [];
    core.send = (text) => void waiting.push(text);
    await act();
    core.send = send;
    for (const text of waiting) send(text);
    await aMoment();
  }

  it("are the ones that are deleted, also while the core is still at a save", async () => {
    const { map, names } = await showNames("A", "B", "C", "D");
    await duringSave(map, async () => {
      for (let times = 0; times < 2; times++) {
        await fireEvent.contextMenu(cardNamed("B"));
        await pickFromMenu("Delete");
      }
    });
    expect(names).toEqual(["A", "C", "D"]);
    expect(map.said).toEqual([{ text: "Gone.", warn: true }]);
  });

  it("are the ones that are dragged, also while the core is still at a save", async () => {
    const { map, names } = await showNames("A", "B", "C", "D");
    const title = (name: string) => within(cardNamed(name)).getAllByText(name)[0] as Element;
    const drags = async (name: string, onto: string, y: number) => {
      await drag(title(name), "dragstart");
      await drag(cardNamed(onto), "dragover", y);
      await drag(cardNamed(onto), "drop", y);
    };
    await duringSave(map, async () => {
      await drags("A", "D", 35);
      await drags("C", "B", 5);
    });
    expect(names).toEqual(["C", "B", "D", "A"]);
  });

  it("are the ones whose menu is open, though an undo moved them", async () => {
    const { map, names } = await showNames("A", "B", "C", "D");
    await fireEvent.contextMenu(cardNamed("B"));
    // The undo.
    names.shift();
    map.change();
    await waitFor(() => expect(screen.queryByRole("group", { name: "A" })).toBeNull());
    await pickFromMenu("Delete");
    await aMoment();
    expect(names).toEqual(["C", "D"]);
  });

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
        { trigger: 2, place: { parent: "1", branch: 0, before: "1/c1" } },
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

  it("open their block when one is pasted or dragged into it, so that it shows", async () => {
    await showGrid([at(nested, 0, 0)]);
    await fireEvent.contextMenu(cardNamed("Wait"));
    await pickFromMenu("Copy");
    await aMoment();
    const title = () => screen.getByRole("button", { name: "Loop - Actions" });
    await fireEvent.click(title());
    await fireEvent.contextMenu(title());
    await pickFromMenu("Paste");
    await waitFor(() => cardNamed("Wait"));
    await fireEvent.click(title());
    await drag(within(cardNamed("Kill")).getAllByText("Kill")[0] as Element, "dragstart");
    await drag(title(), "dragover", 5);
    await drag(title(), "drop", 5);
    await waitFor(() => cardNamed("Wait"));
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

    it("go next to another, before the one that is there", async () => {
      const { map } = await showGrid([at(nested, 0, 0)]);
      await drags("Loop", cardNamed("Kill"), 5);
      await drags("Kill", cardNamed("Loop"), 35);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(2));
      const place = { parent: null, branch: 0 };
      expect(map.asked("moveFunction")).toEqual([
        { trigger: 2, path: "1", target: 2, place: { ...place, before: "0" } },
        { trigger: 2, path: "0", target: 2, place },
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

    /** Functions of 50 pixels below each other, with 4 between two. Gives what is under the mouse below one of them. */
    const gapBelow = (above: string, ...titles: string[]) => {
      titles.forEach((title, at) => {
        cardNamed(title).getBoundingClientRect = () => new DOMRect(0, 54 * at, 300, 50);
      });
      return cardNamed(above).parentElement as Element;
    };

    it("go between two others that they are let go between", async () => {
      const actions = [functionOf("0", "Kill"), functionOf("1", "Wait"), functionOf("2", "Hide")];
      const { map } = await showGrid([at(cardOf(2, "Start", { actions }), 0, 0)]);
      const gap = gapBelow("Wait", "Kill", "Wait", "Hide");
      await drag(barOf("Kill"), "dragstart");
      await drag(gap, "dragover", 53, 54);
      await drag(gap, "drop", 53, 54);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(1));
      const place = { parent: null, branch: 0, before: "2" };
      expect(map.asked("moveFunction")).toEqual([{ trigger: 2, path: "0", target: 2, place }]);
    });

    it("stay in their block when they are let go between two others of it", async () => {
      const inside = ["Kill", "Wait", "Hide"].map((title, at) => functionOf(`0/c${at}`, title));
      const loop = functionOf("0", "Loop", { blocks: [blockOf(1, "Loop - Actions", inside)] });
      const { map } = await showGrid([at(cardOf(2, "Start", { actions: [loop] }), 0, 0)]);
      const gap = gapBelow("Wait", "Kill", "Wait", "Hide");
      await drag(barOf("Kill"), "dragstart");
      await drag(gap, "dragover", 53, 54);
      await drag(gap, "drop", 53, 54);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(1));
      const place = { parent: "0", branch: 1, before: "0/c2" };
      expect(map.asked("moveFunction")).toMatchObject([{ place }]);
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
