// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { CardView, FunctionPlace, FunctionView } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import type { FakeTriggers } from "../scripts/testing.ts";
import {
  aMoment,
  blockOf,
  cardOf,
  drag,
  functionNamed,
  functionOf,
  holdBack,
  lineOf,
  onStage,
  parameterOf,
  pickFromMenu,
  rowOf,
  showStart,
} from "./testing.ts";

afterEach(cleanup);

/** The page with a trigger on the stage, in a core that has these. */
const showLines = (...cards: CardView[]) => showStart({ cards: () => answered(cards) });

/** The title of one of the trigger's own lists. */
const titleOf = (name: string) =>
  screen.getByRole("region", { name }).firstElementChild as HTMLElement;

describe("the functions of a trigger", () => {
  /** A trigger with functions of these names, in a core that finds each by its number, as the real one does. */
  async function showNames(...names: string[]) {
    const pathOf = (name: string) => `#${name.charCodeAt(0)}`;
    const placeOf = (path?: string | null) => names.findIndex((name) => pathOf(name) === path);
    const actions = () =>
      names.map((name) => functionOf(pathOf(name), name, { id: name.charCodeAt(0) }));
    const { map } = await showStart({
      cards: () => answered([cardOf(2, "Start", { actions: actions() })]),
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
    const release = holdBack(map);
    await act();
    await release();
  }

  it("are the ones that are deleted, also while the core is still at a save", async () => {
    const { map, names } = await showNames("A", "B", "C", "D");
    await duringSave(map, async () => {
      for (let times = 0; times < 2; times++) {
        await fireEvent.contextMenu(functionNamed("B"));
        await pickFromMenu("Delete");
      }
    });
    expect(names).toEqual(["A", "C", "D"]);
    expect(map.said).toEqual([{ text: "Gone.", warn: true }]);
  });

  it("are the ones that are dragged, also while the core is still at a save", async () => {
    const { map, names } = await showNames("A", "B", "C", "D");
    const drags = async (name: string, onto: string, y: number) => {
      await drag(lineOf(name), "dragstart");
      await drag(functionNamed(onto), "dragover", y);
      await drag(functionNamed(onto), "drop", y);
    };
    await duringSave(map, async () => {
      await drags("A", "D", 35);
      await drags("C", "B", 5);
    });
    expect(names).toEqual(["C", "B", "D", "A"]);
  });

  it("are the ones whose menu is open, though an undo moved them", async () => {
    const { map, names } = await showNames("A", "B", "C", "D");
    await fireEvent.contextMenu(functionNamed("B"));
    // The undo.
    names.shift();
    map.change();
    await waitFor(() => expect(screen.queryByRole("group", { name: "A" })).toBeNull());
    await pickFromMenu("Delete");
    await aMoment();
    expect(names).toEqual(["C", "D"]);
  });

  const unit = parameterOf("0/p0", { text: "Triggering unit", kind: "function", value: "It" });
  const inner = [functionOf("1/c0", "Wait"), functionOf("1/c1", "Leave", { enabled: false })];
  const nested = cardOf(2, "Start", {
    conditions: [functionOf("2", "Is Alive", { kind: "condition" })],
    actions: [
      functionOf("0", "Kill", { parameters: [unit] }),
      functionOf("1", "Loop", { blocks: [blockOf(0, "Loop - Actions", inner)] }),
    ],
  });

  it("say World Editor's sentence, and the title alone for what only holds others", async () => {
    await showLines(nested);
    const texts = ["Kill", "Loop"].map((name) =>
      functionNamed(name).textContent?.replaceAll("\n", ""),
    );
    expect(texts[0]?.trim()).toBe("Unit - Kill Triggering unit");
    expect(lineOf("Loop").textContent?.trim()).toBe("Unit - Loop");
  });

  it("have a menu that switches them off, deletes them and changes them", async () => {
    const { map } = await showLines(nested);
    await fireEvent.contextMenu(functionNamed("Wait"));
    await pickFromMenu("Disable");
    await fireEvent.contextMenu(functionNamed("Leave"));
    await pickFromMenu("Enable");
    await fireEvent.contextMenu(functionNamed("Kill"));
    await pickFromMenu("Delete");
    await waitFor(() => expect(map.asked("deleteFunction")).toEqual([{ trigger: 2, path: "0" }]));
    expect(map.asked("enableFunction")).toEqual([
      { trigger: 2, path: "1/c0", enabled: false },
      { trigger: 2, path: "1/c1", enabled: true },
    ]);
  });

  it("are switched back by their menu though the core has yet to answer", async () => {
    const { map } = await showLines(nested);
    const release = holdBack(map);
    for (const command of ["Disable", "Enable", "Disable"]) {
      await fireEvent.contextMenu(functionNamed("Wait"));
      await pickFromMenu(command);
    }
    await release();
    const sent = [false, true, false].map((enabled) => ({ trigger: 2, path: "1/c0", enabled }));
    expect(map.asked("enableFunction")).toEqual(sent);
  });

  it("are pasted after another or into a block, once one of the kind is copied", async () => {
    const { map } = await showLines(nested);
    const pasteOf = async (element: Element) => {
      await fireEvent.contextMenu(element);
      return screen.findByRole("menuitem", { name: "Paste" });
    };
    const isOff = (entry: Element) => entry.hasAttribute("data-disabled");
    expect(isOff(await pasteOf(functionNamed("Wait")))).toBe(true);
    await pickFromMenu("Copy");
    await waitFor(() => expect(map.asked("copyFunction")).toEqual([{ trigger: 2, path: "1/c0" }]));
    await aMoment();
    expect(isOff(await pasteOf(functionNamed("Is Alive")))).toBe(true);
    await pasteOf(functionNamed("Wait"));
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

  it("are pasted into another trigger too, whose list may be empty", async () => {
    const { map } = await showLines(nested, cardOf(7, "Old"));
    await fireEvent.contextMenu(functionNamed("Wait"));
    await pickFromMenu("Copy");
    await waitFor(() => expect(map.asked("copyFunction")).toHaveLength(1));
    await aMoment();
    await fireEvent.click(await rowOf("Old"));
    await onStage("Old");
    await fireEvent.contextMenu(titleOf("Conditions"));
    const paste = await screen.findByRole("menuitem", { name: "Paste" });
    expect(paste.hasAttribute("data-disabled")).toBe(true);
    await fireEvent.contextMenu(titleOf("Actions"));
    await waitFor(() => screen.getByRole("menuitem", { name: "New Action" }));
    await pickFromMenu("Paste");
    await waitFor(() => expect(map.asked("pasteFunction")).toEqual([{ trigger: 7, place: {} }]));
  });

  it("close and open with their block", async () => {
    await showLines(nested);
    await fireEvent.click(screen.getByRole("button", { name: "Loop - Actions" }));
    expect(screen.queryByRole("group", { name: "Wait" })).toBeNull();
    await fireEvent.click(screen.getByRole("button", { name: "Loop - Actions" }));
    functionNamed("Wait");
  });

  it("open their block when one is pasted or dragged into it, so that it shows", async () => {
    await showLines(nested);
    await fireEvent.contextMenu(functionNamed("Wait"));
    await pickFromMenu("Copy");
    await aMoment();
    const title = () => screen.getByRole("button", { name: "Loop - Actions" });
    await fireEvent.click(title());
    await fireEvent.contextMenu(title());
    await pickFromMenu("Paste");
    await waitFor(() => functionNamed("Wait"));
    await fireEvent.click(title());
    await drag(lineOf("Kill"), "dragstart");
    await drag(title(), "dragover", 5);
    await drag(title(), "drop", 5);
    await waitFor(() => functionNamed("Wait"));
  });

  it("stay closed when others come and go, another item is selected, or they are moved", async () => {
    const loop = (path: string, id: number, name: string, inside: FunctionView[] = []) => {
      const held = [functionOf(`${path}/c0`, `Wait in ${name}`), ...inside];
      return functionOf(path, name, { id, blocks: [blockOf(0, `${name} - Actions`, held)] });
    };
    const holds = (...actions: FunctionView[]) => [cardOf(2, "Start", { actions })];
    const isOpen = (name: string) =>
      screen.getByRole("button", { name: `${name} - Actions` }).ariaExpanded === "true";
    const areOpen = () => ["First", "Second"].map(isOpen);

    const { map } = await showLines(
      ...holds(functionOf("0", "Kill"), loop("1", -1, "First"), loop("2", -2, "Second")),
    );
    await fireEvent.click(screen.getByRole("button", { name: "First - Actions" }));
    expect(areOpen()).toEqual([false, true]);
    map.answers.cards = () => answered(holds(loop("0", -1, "First"), loop("1", -2, "Second")));
    map.change();
    await waitFor(() => expect(screen.queryByRole("group", { name: "Kill" })).toBeNull());
    expect(areOpen()).toEqual([false, true]);

    await fireEvent.click(await rowOf("Setup"));
    await onStage("Setup");
    await fireEvent.click(await rowOf("Start"));
    await onStage("Start");
    expect(areOpen()).toEqual([false, true]);

    map.answers.cards = () => answered(holds(loop("0", -2, "Second", [loop("0/c1", -1, "First")])));
    map.change();
    await waitFor(() => within(functionNamed("Second")).getByRole("group", { name: "First" }));
    expect(areOpen()).toEqual([false, true]);
  });

  describe("dragged", () => {
    async function drags(title: string, onto: Element, y: number) {
      await drag(lineOf(title), "dragstart");
      await drag(onto, "dragover", y);
      await drag(onto, "drop", y);
    }

    it("go next to another, before the one that is there", async () => {
      const { map } = await showLines(nested);
      await drags("Loop", functionNamed("Kill"), 5);
      await drags("Kill", functionNamed("Loop"), 35);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(2));
      const place = { parent: null, branch: 0 };
      expect(map.asked("moveFunction")).toEqual([
        { trigger: 2, path: "1", target: 2, place: { ...place, before: "0" } },
        { trigger: 2, path: "0", target: 2, place },
      ]);
    });

    it("go into a block, last in it, and out of it to the trigger's own list", async () => {
      const { map } = await showLines(nested);
      await drags("Kill", screen.getByRole("button", { name: "Loop - Actions" }), 5);
      await drags("Wait", screen.getByRole("region", { name: "Actions" }), 5);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(2));
      expect(map.asked("moveFunction")).toEqual([
        { trigger: 2, path: "0", target: 2, place: { parent: "1", branch: 0 } },
        { trigger: 2, path: "1/c0", target: 2, place: {} },
      ]);
    });

    it("do not go on themselves, into themselves, or where another kind is", async () => {
      const { map } = await showLines(nested);
      await drags("Kill", functionNamed("Kill"), 5);
      await drags("Loop", functionNamed("Wait"), 5);
      await drags("Loop", screen.getByRole("button", { name: "Loop - Actions" }), 5);
      await drags("Kill", functionNamed("Is Alive"), 5);
      await aMoment();
      expect(map.asked("moveFunction")).toEqual([]);
    });

    /** Functions of 50 pixels below each other, with 4 between two. Gives what is under the mouse below one of them. */
    const gapBelow = (above: string, ...titles: string[]) => {
      titles.forEach((title, at) => {
        functionNamed(title).getBoundingClientRect = () => new DOMRect(0, 54 * at, 300, 50);
      });
      return functionNamed(above).parentElement as Element;
    };

    it("go between two others that they are let go between", async () => {
      const actions = [functionOf("0", "Kill"), functionOf("1", "Wait"), functionOf("2", "Hide")];
      const { map } = await showLines(cardOf(2, "Start", { actions }));
      const gap = gapBelow("Wait", "Kill", "Wait", "Hide");
      await drag(lineOf("Kill"), "dragstart");
      await drag(gap, "dragover", 53, 54);
      await drag(gap, "drop", 53, 54);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(1));
      const place = { parent: null, branch: 0, before: "2" };
      expect(map.asked("moveFunction")).toEqual([{ trigger: 2, path: "0", target: 2, place }]);
    });

    it("stay in their block when they are let go between two others of it", async () => {
      const inside = ["Kill", "Wait", "Hide"].map((title, at) => functionOf(`0/c${at}`, title));
      const loop = functionOf("0", "Loop", { blocks: [blockOf(1, "Loop - Actions", inside)] });
      const { map } = await showLines(cardOf(2, "Start", { actions: [loop] }));
      const gap = gapBelow("Wait", "Kill", "Wait", "Hide");
      await drag(lineOf("Kill"), "dragstart");
      await drag(gap, "dragover", 53, 54);
      await drag(gap, "drop", 53, 54);
      await waitFor(() => expect(map.asked("moveFunction")).toHaveLength(1));
      const place = { parent: "0", branch: 1, before: "0/c2" };
      expect(map.asked("moveFunction")).toMatchObject([{ place }]);
    });

    it("light the title of the list they would go in, until they leave it", async () => {
      await showLines(nested);
      const isLit = () => titleOf("Actions").className.includes("bg-accent-background");
      expect(isLit()).toBe(false);
      await drag(lineOf("Kill"), "dragstart");
      await drag(screen.getByRole("region", { name: "Actions" }), "dragover");
      expect(isLit()).toBe(true);
      await drag(screen.getByRole("group", { name: "Lines" }), "dragover");
      expect(isLit()).toBe(false);
    });
  });
});
