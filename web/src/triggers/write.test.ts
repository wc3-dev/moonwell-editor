// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { FunctionView, Meaning } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import type { Answers } from "../scripts/testing.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import {
  aMoment,
  blockOf,
  cardOf,
  catalogOf,
  choicesOf,
  entryOf,
  functionOf,
  holdBack,
  meaningOf,
  onStage,
  parameterOf,
  pickFromMenu,
  press,
  rowOf,
  showPanels,
  showStart,
  typeOn,
} from "./testing.ts";

showPanels();
afterEach(cleanup);

const catalog = catalogOf(
  entryOf("KillUnit", {
    title: "Unit - Kill",
    sentence: [
      { text: "Kill ", argument: null },
      { text: "Unit", argument: 0 },
    ],
    hint: "It dies.",
    often: 1,
  }),
  entryOf("CreateUnits", { title: "Unit - Create Units", often: 0 }),
  entryOf("DoNothing", { title: "Do Nothing", category: "TC_NOTHING" }),
  entryOf("MapStart", { title: "Map - Start", kind: "event", often: 0 }),
  entryOf("CompareUnits", {
    title: "Unit Comparison",
    kind: "condition",
    sentence: [
      { text: "Value", argument: 0 },
      { text: " ", argument: null },
      { text: "Operator", argument: 1 },
    ],
    often: 0,
  }),
);

const box = () => screen.queryByRole<HTMLInputElement>("combobox");
const listed = () =>
  within(screen.getByRole("listbox"))
    .queryAllByRole("option")
    .map((each) => each.textContent?.trim());
const option = (name: string | RegExp) =>
  within(screen.getByRole("listbox")).findByRole("option", { name });
const key = (key: string) => fireEvent.keyDown(box() as Element, { key });
const type = (value: string) => fireEvent.input(box() as Element, { target: { value } });
/** The button that adds to a list, or to its first block that has one. */
const add = (name = "New Action", at = 0) =>
  fireEvent.click(screen.getAllByRole("button", { name })[at] as Element);

/** The first trigger with some actions. A line means what the test says, and what is added comes last. */
async function showLines(
  actions: FunctionView[] = [],
  meanings: Meaning[] = [],
  answers: Answers = {},
) {
  let shown = actions;
  const page = await showStart({
    catalog: () => answered(catalog),
    cards: () => answered([cardOf(2, "Start", { actions: shown })]),
    choices: () => answered(choicesOf()),
    meanings: () => answered(meanings),
    ...answers,
  });
  const becomes = (...next: FunctionView[]) => {
    shown = next;
  };
  return { ...page, becomes };
}

describe("a line that is written", () => {
  it("is asked for in the trigger itself, with the functions used most, and those of a category", async () => {
    await showLines();
    await add();
    await waitFor(() => expect(document.activeElement).toBe(box()));
    expect(listed()).toEqual(["CreateUnits", "Kill Unit"]);
    await fireEvent.click(screen.getByRole("button", { name: "General" }));
    expect(listed()).toEqual(["DoNothing"]);
    await key("Escape");
    await waitFor(() => expect(box()).toBeNull());
    await add("New Event");
    await waitFor(() => expect(listed()).toEqual(["MapStart"]));
    await key("Escape");
    await waitFor(() => expect(box()).toBeNull());
    // One whose sentence is only its values goes by its title.
    await add("New Condition");
    await waitFor(() => expect(listed()).toEqual(["Unit Comparison"]));
  });

  it("shows what its words mean before it is one, and what of them is not understood", async () => {
    const said = [
      { text: "Add ", said: null },
      { text: "50", said: true },
    ];
    const gold = meaningOf("AddGold", { sentence: said, unused: ["soon"] });
    const { map } = await showLines([], [gold]);
    await add();
    await type("50 gold soon");
    await option(/^Add 50/);
    screen.getByText("Not understood: “soon”");
    const asked = { trigger: 2, kind: "action", line: "50 gold soon", changes: null, pointed: [] };
    expect(map.asked("meanings").at(-1)).toMatchObject(asked);
    expect(map.asked("addFunction")).toEqual([]);
  });

  it("is added with its values by Enter, and the next is written under it", async () => {
    const values = [{ kind: "value", value: "50", inside: null } as const];
    const wait = functionOf("0", "Wait");
    const page = await showLines([wait], [meaningOf("AddGold", { values })], {
      addFunction: () => {
        page.becomes(wait, functionOf("1", "Add Gold"));
        return answered("1");
      },
    });
    await add();
    await type("50 gold");
    await key("Enter");
    const place = { parent: null, branch: 0 };
    const gold = { trigger: 2, kind: "action", place, name: "AddGold", values, test: null };
    await waitFor(() => expect(page.map.asked("addFunction")).toEqual([gold]));
    await waitFor(() => expect(box()?.value).toBe(""));
    await key("Escape");
    await waitFor(() => expect(box()).toBeNull());
  });

  it("asks for the values that nothing was said of when one of them has none", async () => {
    const page = await showLines([], [], {
      addFunction: () => {
        const count = parameterOf("0/p0", { name: "Number", text: "1", kind: "value" });
        const who = parameterOf("0/p1", { name: "Who", text: "Unit" });
        page.becomes(functionOf("0", "Create", { parameters: [count, who] }));
        return answered("0");
      },
    });
    await add();
    await fireEvent.click(await option("CreateUnits"));
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Number"));
  });

  it("goes into the block it was asked for in", async () => {
    const loop = functionOf("0", "Loop", { blocks: [blockOf(1, "Loop - Actions", [])] });
    const { map } = await showLines([loop]);
    const card = within(screen.getByRole("group", { name: "Loop" }));
    await fireEvent.click(card.getByRole("button", { name: "New Action" }));
    await fireEvent.click(await option("Kill Unit"));
    const place = { parent: "0", branch: 1 };
    await waitFor(() => expect(map.asked("addFunction")).toMatchObject([{ place }]));
  });

  it("opens the block that it goes into, and those around it, when they were closed", async () => {
    const inner = functionOf("0/c0", "Inner", { blocks: [blockOf(1, "Inner - Actions", [])] });
    const outer = functionOf("0", "Outer", { blocks: [blockOf(1, "Outer - Actions", [inner])] });
    const { subject } = await showLines([outer]);
    const title = (name: string) => screen.getByRole("button", { name });
    await fireEvent.click(title("Inner - Actions"));
    const card = within(screen.getByRole("group", { name: "Inner" }));
    await fireEvent.click(card.getByRole("button", { name: "New Action" }));
    await waitFor(() => expect(document.activeElement).toBe(box()));
    expect(title("Inner - Actions").ariaExpanded).toBe("true");
    await key("Escape");
    await waitFor(() => expect(box()).toBeNull());

    // Also when the closed one is around it, as for a line under one that is lit.
    const { editor } = subject.page.stage.props as { editor: TriggerEditor };
    editor.toggleBlock(outer, blockOf(1, "", []));
    await waitFor(() => expect(screen.queryByRole("group", { name: "Inner" })).toBeNull());
    editor.functions.askUnder(2, inner);
    await waitFor(() => expect(document.activeElement).toBe(box()));
    screen.getByRole("group", { name: "Inner" });
  });

  it("has the first in view that Enter takes, wherever the list was scrolled to", async () => {
    await showLines([], [meaningOf("AddGold")]);
    await add();
    await waitFor(() => expect(listed()).toHaveLength(2));
    const list = () => screen.getByRole("listbox");
    list().scrollTop = 300;
    await fireEvent.click(screen.getByRole("button", { name: "General" }));
    expect(list().scrollTop).toBe(0);
    list().scrollTop = 300;
    await type("gold");
    await option("AddGold");
    expect(list().scrollTop).toBe(0);
  });

  it("goes on in the first empty block of what it became", async () => {
    const page = await showLines([], [meaningOf("IfMultiple")], {
      addFunction: () => {
        page.becomes(
          functionOf("0", "If", {
            blocks: [
              { ...blockOf(0, "If", [functionOf("0/c0", "Is Hero")]), kind: "condition" },
              blockOf(1, "Then", []),
            ],
          }),
        );
        return answered("0");
      },
    });
    await add();
    await type("if hero");
    await key("Enter");
    await waitFor(() => expect(page.map.asked("addFunction")).toHaveLength(1));
    await waitFor(() => expect(box()?.value).toBe(""));
    await fireEvent.click(await option("Kill Unit"));
    const place = { parent: "0", branch: 1 };
    await waitFor(() => expect(page.map.asked("addFunction").at(-1)).toMatchObject({ place }));
  });

  it("is of any kind by a key, and goes to the list of its own", async () => {
    const { command, map } = await showLines([], [meaningOf("UnitDies", { kind: "event" })]);
    await command("addFunction").run();
    await waitFor(() => expect(document.activeElement).toBe(box()));
    expect(box()?.getAttribute("aria-label")).toBe("New Function");
    expect(listed()).toEqual([
      expect.stringMatching(/^MapStart\s*Event$/),
      expect.stringMatching(/^Unit Comparison\s*Condition$/),
      expect.stringMatching(/^CreateUnits\s*Action$/),
      expect.stringMatching(/^Kill Unit\s*Action$/),
    ]);
    await type("dies");
    await option(/^UnitDies\s*Event$/);
    expect(map.asked("meanings").at(-1)).toMatchObject({ kind: null, line: "dies" });
    await key("Enter");
    const place = { parent: null, branch: 0 };
    const dies = { trigger: 2, kind: "event", place, name: "UnitDies", values: [], test: null };
    await waitFor(() => expect(map.asked("addFunction")).toEqual([dies]));
  });

  it("takes the place of one that the user changes", async () => {
    const made = functionOf("9", "Create", { parameters: [parameterOf("9/p0")] });
    const { map, becomes } = await showLines([functionOf("0", "Kill", { name: "KillUnit" })], [], {
      changeFunction: () => {
        becomes(made);
        return answered("9");
      },
    });
    await fireEvent.contextMenu(screen.getByRole("group", { name: "Kill" }));
    await pickFromMenu("Change function");
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Change function"));
    expect(screen.queryByRole("group", { name: "Kill" })).toBeNull();
    await fireEvent.click(await option("CreateUnits"));
    const other = { trigger: 2, path: "0", name: "CreateUnits", values: [], test: null };
    await waitFor(() => expect(map.asked("changeFunction")).toEqual([other]));
    // It is a new one, whose first value is asked for.
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Unit"));
  });

  it("starts on the one that is changed, so that Enter changes nothing", async () => {
    const nothing = functionOf("0", "Nothing", { name: "DoNothing", category: "TC_NOTHING" });
    const { map } = await showLines([nothing, functionOf("1", "Lost", { name: "Unknown" })]);
    const change = async (name: string) => {
      await fireEvent.dblClick(
        screen.getByRole("group", { name }).querySelector("[data-line]") as Element,
      );
      await waitFor(() => expect(box()?.ariaLabel).toBe("Change function"));
    };
    const lit = () => screen.getByRole("option", { selected: true }).textContent?.trim();
    await change("Nothing");
    expect(lit()).toBe("DoNothing");
    await key("Enter");
    await waitFor(() => expect(box()).toBeNull());
    // Nor does it for one that the game's data does not have.
    await change("Lost");
    await key("Enter");
    await waitFor(() => expect(box()).toBeNull());
    expect(map.asked("changeFunction")).toEqual([]);
    await change("Lost");
    await key("ArrowDown");
    await key("Enter");
    await waitFor(() => expect(map.asked("changeFunction")).toMatchObject([{ name: "KillUnit" }]));
  });

  it("says why the core refused it, and stays", async () => {
    const no = () => refused("badPlace", "Not there.");
    await showLines([], [meaningOf("AddGold")], { addFunction: no });
    await add();
    await type("gold");
    await key("Enter");
    await screen.findByText("Not there.");
    expect(box()?.value).toBe("gold");
    // Typed on, it is mended.
    await typeOn(box() as HTMLInputElement, "s");
    expect(box()?.value).toBe("golds");
  });

  it("stays until a press on a value over it is over, so that this gets its click", async () => {
    const held = parameterOf("0/p0", { name: "Number", text: "2" });
    await showLines([functionOf("0", "One", { parameters: [held] })]);
    await add();
    await aMoment();
    const value = screen.getByRole("button", { name: "2" });
    await fireEvent.pointerDown(value, { clientX: 700, clientY: 500 });
    await aMoment();
    expect(box()?.ariaLabel).toBe("New Action");
    await fireEvent.pointerUp(value);
    await fireEvent.click(value);
    await aMoment();
    expect(box()?.ariaLabel).toBe("Number");
  });

  it("is what its words mean when Enter is pressed, whatever showed before or is typed since", async () => {
    const means: Record<string, Meaning[]> = {
      "5": [meaningOf("Wait")],
      kill: [meaningOf("One"), meaningOf("Two"), meaningOf("Three")],
      "kill hero": [meaningOf("Best"), meaningOf("Second"), meaningOf("Third")],
    };
    const page = await showLines([], [], {
      meanings: ({ line }: { line: string }) => answered(means[line] ?? [meaningOf("AddGold")]),
      addFunction: () => {
        page.becomes(functionOf("0", "Added"));
        return answered("0");
      },
    });
    const added = () => page.map.asked("addFunction").at(-1);
    await add();
    await type("5");
    await option("Wait");
    await type("50 gold");
    await key("Enter");
    await typeOn(box() as HTMLInputElement, "k");
    await waitFor(() => expect(added()).toMatchObject({ name: "AddGold" }));
    await waitFor(() => expect(screen.getByRole("group", { name: "Added" })).toBeDefined());
    // That is the next line's.
    await waitFor(() => expect(box()?.value).toBe("k"));
    await aMoment();

    await type("kill");
    await option("One");
    await key("ArrowDown");
    await key("ArrowDown");
    await type("kill hero");
    await key("Enter");
    await waitFor(() => expect(added()).toMatchObject({ name: "Best" }));
  });

  it("is the one that was clicked, though the words are read anew meanwhile", async () => {
    const { map } = await showLines([], [], {
      meanings: ({ line }: { line: string }) =>
        answered(line === "kill" ? [meaningOf("One"), meaningOf("Two")] : [meaningOf("Best")]),
    });
    await add();
    await type("kill");
    const two = await option("Two");
    await type("kill hero");
    await fireEvent.click(two);
    await waitFor(() => expect(map.asked("addFunction")).toMatchObject([{ name: "Two" }]));
  });

  it("has what is typed after it was taken go to the value that is asked for", async () => {
    const page = await showLines([], [meaningOf("CreateUnits")], {
      addFunction: () => {
        const count = parameterOf("0/p0", { name: "Number", text: "1", kind: "none" });
        page.becomes(functionOf("0", "Create", { parameters: [count] }));
        return answered("0");
      },
      choices: () => answered(choicesOf({ value: true })),
    });
    await add();
    await type("create");
    await key("Tab");
    await typeOn(box() as HTMLInputElement, "7");
    await waitFor(() => expect(box()?.ariaLabel).toBe("Number"));
    expect(box()?.value).toBe("7");
  });

  const lines = () => screen.getByRole("group", { name: "Lines" });

  it("leaves the cursor in what was pressed beside it", async () => {
    await showLines([functionOf("0", "One")]);
    for (const name of ["Comment", "Filter triggers"]) {
      await add();
      await aMoment();
      const other = screen.getByRole("textbox", { name });
      await press(other);
      await waitFor(() => expect(box()).toBeNull());
      await aMoment();
      expect(document.activeElement).toBe(other);
    }
  });

  describe("and taken while the core is at a save", () => {
    /** Two triggers, a line taken in the first, and what has the core answer. */
    async function takes(answers: Answers = {}) {
      let actions: FunctionView[] = [];
      const page = await showLines([], [meaningOf("KillUnit")], {
        cards: () => answered([cardOf(2, "Start", { actions }), cardOf(3, "Next")]),
        addFunction: () => {
          actions = [functionOf("9", "Kill")];
          return answered("9");
        },
        ...answers,
      });
      page.map.tree = {
        ...page.map.tree,
        items: page.map.tree.items.map((each) =>
          each.id === 3 ? { ...each, kind: "trigger", name: "Next" } : each,
        ),
      };
      page.map.change();
      await rowOf("Next");
      await add();
      await type("kill");
      await option(/KillUnit/);
      const release = holdBack(page.map);
      await key("Enter");
      await aMoment();
      return { ...page, release };
    }

    it("leaves the user in the trigger they went on to, with what they type there", async () => {
      const { map, release } = await takes();
      await fireEvent.click(await rowOf("Next"));
      await onStage("Next");
      await add();
      await type("my text");
      await release();
      await waitFor(() => expect(map.asked("addFunction")).toHaveLength(1));
      await aMoment();
      expect(await onStage("Next")).toBeDefined();
      expect(box()?.value).toBe("my text");
    });

    it("stays closed after Esc, and the status bar says why the core refused it", async () => {
      const { map, release } = await takes({ addFunction: () => refused("notThere", "Gone.") });
      await key("Escape");
      await release();
      await waitFor(() => expect(map.said).toEqual([{ text: "Gone.", warn: true }]));
      expect(box()).toBeNull();
    });
  });

  it("closes when an undo takes away what it is under, and the lines have the keys", async () => {
    const { map, becomes } = await showLines([functionOf("0", "One"), functionOf("1", "Two")]);
    await fireEvent.keyDown(lines(), { key: "ArrowUp" });
    await fireEvent.keyDown(lines(), { key: "Enter" });
    await waitFor(() => expect(document.activeElement).toBe(box()));
    becomes(functionOf("0", "One"));
    map.change();
    await waitFor(() => expect(box()).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(lines()));
    // It does not come back with what it was under.
    becomes(functionOf("0", "One"), functionOf("1", "Two"));
    map.change();
    await screen.findByRole("group", { name: "Two" });
    expect(box()).toBeNull();
  });

  it("closes when an undo moves what it is under out of its block", async () => {
    const moved = functionOf("1", "Moved");
    const loop = (...inside: FunctionView[]) =>
      functionOf("0", "Loop", { blocks: [blockOf(0, "Loop - Actions", inside)] });
    const { map, becomes } = await showLines([loop(moved)]);
    await fireEvent.keyDown(lines(), { key: "ArrowUp" });
    await fireEvent.keyDown(lines(), { key: "Enter" });
    await waitFor(() => expect(box()).not.toBeNull());
    becomes(loop(), moved);
    map.change();
    await waitFor(() => expect(box()).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(lines()));
    expect(screen.getByRole("button", { name: "New Event" })).toBeDefined();
  });

  it("is not there to begin in triggers that cannot be edited", async () => {
    await showStart({ catalog: () => answered(catalog) }, { problem: "They are damaged." });
    expect(screen.queryByRole("button", { name: "New Action" })).toBeNull();
    await aMoment();
    expect(box()).toBeNull();
  });
});
