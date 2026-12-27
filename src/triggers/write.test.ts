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
  meaningOf,
  parameterOf,
  pickFromMenu,
  showCards,
  showPanels,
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
/** The + of a list on the first card, or of its first block that has one. */
const add = (name = "New Action", at = 0) =>
  fireEvent.click(screen.getAllByRole("button", { name })[at] as Element);

/** The first category's grid with a card that has some actions. A line means what the test says, and what is added comes last. */
async function showLines(
  actions: FunctionView[] = [],
  meanings: Meaning[] = [],
  answers: Answers = {},
) {
  let shown = actions;
  const page = await showCards({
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
    expect(box()?.getAttribute("aria-label")).toBe("New event, condition or action");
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
    const { map } = await showLines([functionOf("0", "Kill", { name: "KillUnit" })]);
    await fireEvent.contextMenu(screen.getByRole("group", { name: "Kill" }));
    await pickFromMenu("Change function");
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Change function"));
    expect(screen.queryByRole("group", { name: "Kill" })).toBeNull();
    await fireEvent.click(await option("CreateUnits"));
    const other = { trigger: 2, path: "0", name: "CreateUnits", values: [], test: null };
    await waitFor(() => expect(map.asked("changeFunction")).toEqual([other]));
  });

  it("says why the core refused it, and stays", async () => {
    const no = () => refused("badPlace", "Not there.");
    await showLines([], [meaningOf("AddGold")], { addFunction: no });
    await add();
    await type("gold");
    await key("Enter");
    await screen.findByText("Not there.");
    expect(box()?.value).toBe("gold");
  });

  it("is not there to begin in triggers that cannot be edited", async () => {
    await showCards({ catalog: () => answered(catalog) }, { problem: "They are damaged." });
    expect(screen.queryByRole("button", { name: "New Action" })).toBeNull();
    await aMoment();
    expect(box()).toBeNull();
  });
});
