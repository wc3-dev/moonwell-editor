// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { answered } from "../bridge/testing.ts";
import {
  blockOf,
  cardOf,
  catalogOf,
  drag,
  entryOf,
  functionOf,
  parameterOf,
  pickFromMenu,
  showCards,
  spell,
} from "./testing.ts";

afterEach(cleanup);

const catalog = catalogOf(
  entryOf("KillUnit", {
    title: "Unit - Kill",
    sentence: [
      { text: "Kill ", argument: null },
      { text: "Unit", argument: 0 },
    ],
    hint: "It dies.",
  }),
  entryOf("CreateUnits", { title: "Unit - Create Units" }),
  entryOf("DoNothing", { title: "Do Nothing", category: "TC_NOTHING" }),
  entryOf("MapStart", { title: "Map - Start", kind: "event" }),
);
const answers = { catalog: () => answered(catalog) };

const shelf = () => within(screen.getByRole("region", { name: "Functions" }));
const list = (name = "Actions") => within(shelf().getByRole("listbox", { name }));
const listed = (name?: string) =>
  list(name)
    .queryAllByRole("option")
    .map((each) => each.textContent?.trim());
const chosen = () => list().getByRole("option", { selected: true }).textContent?.trim();
const option = (name: string) => list().getByRole("option", { name });
const box = () => shelf().getByRole<HTMLInputElement>("textbox", { name: "Filter functions" });
const type = (value: string) => fireEvent.input(box(), { target: { value } });
const button = (name: string) => shelf().getByRole<HTMLButtonElement>("button", { name });
/** The + of the first card's actions. */
const add = () =>
  fireEvent.click(screen.getAllByRole("button", { name: "New Action" })[0] as Element);

describe("the functions on the shelf", () => {
  it("are those of the kind by their titles, with the first chosen", async () => {
    await showCards(answers);
    expect(listed()).toEqual(["Do Nothing", "Unit - Create Units", "Unit - Kill"]);
    expect(chosen()).toBe("Do Nothing");
    await fireEvent.click(button("Events"));
    expect(listed("Events")).toEqual(["Map - Start"]);
  });

  it("are found by the words typed and their category, with the sentence and the hint of the one chosen", async () => {
    await showCards(answers);
    await type("kill uni");
    expect(listed()).toEqual(["Unit - Kill"]);
    shelf().getByText("Kill [Unit]");
    shelf().getByText("It dies.");
    await type("nobody");
    shelf().getByText("No function matches.");
    expect(button("Add").disabled).toBe(true);
    await type("");
    const categories = within(shelf().getByRole("listbox", { name: "Category" }));
    await fireEvent.click(categories.getByRole("option", { name: "General" }));
    expect(listed()).toEqual(["Do Nothing"]);
  });

  it("go last in the trigger selected, by the arrow keys and Enter, one after another", async () => {
    const { map } = await showCards(answers);
    shelf().getByText("Goes last in Start › Actions");
    for (const key of ["ArrowUp", "ArrowDown", "ArrowDown", "ArrowDown"]) {
      await fireEvent.keyDown(box(), { key });
    }
    expect(chosen()).toBe("Unit - Kill");
    await fireEvent.keyDown(box(), { key: "Enter" });
    const kill = { trigger: 2, kind: "action", place: {}, name: "KillUnit" };
    await waitFor(() => expect(map.asked("addFunction")).toEqual([kill]));
    await fireEvent.dblClick(option("Do Nothing"));
    await waitFor(() => expect(map.asked("addFunction")).toHaveLength(2));
    await fireEvent.click(option("Unit - Create Units"));
    await fireEvent.click(button("Add"));
    await waitFor(() => expect(map.asked("addFunction")).toHaveLength(3));
    const names = map.asked("addFunction").map((args) => (args as { name: string }).name);
    expect(names).toEqual(["KillUnit", "DoNothing", "CreateUnits"]);
  });

  it("have the cursor in their box, which is empty, once the user asks for one on a card", async () => {
    await showCards(answers);
    await type("nobody");
    await add();
    await waitFor(() => expect(document.activeElement).toBe(box()));
    expect(box().value).toBe("");
  });

  it("open the first parameter that has no value of the one added", async () => {
    let actions = [functionOf("0", "Wait")];
    await showCards({
      ...answers,
      cards: () => answered([cardOf(2, "Start", { actions })]),
      addFunction: () => {
        const parameters = [
          parameterOf("1/p0", { name: "Number", text: "1", kind: "value" }),
          parameterOf("1/p1", { name: "Who", text: "Unit" }),
        ];
        actions = [...actions, functionOf("1", "Kill", { parameters })];
        return answered("1");
      },
    });
    await fireEvent.keyDown(box(), { key: "Enter" });
    const values = within(screen.getByRole("complementary", { name: "Values" }));
    await waitFor(() => expect(values.getByRole("heading").textContent).toMatch(/Kill.*Who/s));
    // The cursor stays, for the next one.
    expect(document.activeElement).not.toBe(values.queryByRole("textbox"));
  });

  it("go into the block that the user asked at, until another trigger is selected", async () => {
    const loop = functionOf("0", "Loop", { blocks: [blockOf(1, "Loop - Actions", [])] });
    const { map } = await showCards({
      ...answers,
      cards: () => answered([cardOf(2, "Start", { actions: [loop] }), spell]),
    });
    const card = within(screen.getByRole("group", { name: "Loop" }));
    await fireEvent.click(card.getByRole("button", { name: "New Action" }));
    shelf().getByText("Goes last in Start › Loop › Loop - Actions");
    await fireEvent.keyDown(box(), { key: "Enter" });
    const place = { parent: "0", branch: 1 };
    await waitFor(() => expect(map.asked("addFunction")).toMatchObject([{ place }]));
    await fireEvent.click(button("Put it at the end of the trigger instead"));
    shelf().getByText("Goes last in Start › Actions");
    await fireEvent.click(card.getByRole("button", { name: "New Action" }));
    await fireEvent.keyDown(box(), { key: "Escape" });
    shelf().getByText("Goes last in Start › Actions");
    await fireEvent.click(card.getByRole("button", { name: "New Action" }));
    await fireEvent.pointerDown(screen.getByRole("group", { name: "Spell" }));
    shelf().getByText("Select a trigger to add to, or drag it onto one.");
    await fireEvent.pointerDown(screen.getByRole("group", { name: "Start" }));
    shelf().getByText("Goes last in Start › Actions");
  });

  it("take the place of one that the user changes, which is the one chosen at first", async () => {
    const card = cardOf(2, "Start", { actions: [functionOf("0", "Kill", { name: "KillUnit" })] });
    const { map } = await showCards({ ...answers, cards: () => answered([card]) });
    await fireEvent.contextMenu(screen.getByRole("group", { name: "Kill" }));
    await pickFromMenu("Change function");
    shelf().getByText("In place of Start › Kill");
    expect(chosen()).toBe("Unit - Kill");
    await fireEvent.click(option("Unit - Create Units"));
    await fireEvent.click(button("Change"));
    await waitFor(() =>
      expect(map.asked("changeFunction")).toEqual([{ trigger: 2, path: "0", name: "CreateUnits" }]),
    );
    await waitFor(() => button("Add"));
  });

  it("go where they are dragged, on any card", async () => {
    const { map } = await showCards({
      ...answers,
      cards: () =>
        answered([cardOf(2, "Start", { actions: [functionOf("0", "Wait")] }), cardOf(3, "Other")]),
    });
    await drag(option("Unit - Kill"), "dragstart");
    await drag(screen.getByRole("group", { name: "Wait" }), "dragover", 5);
    await drag(screen.getByRole("group", { name: "Wait" }), "drop", 5);
    const kill = { trigger: 2, kind: "action", name: "KillUnit" };
    const before = { parent: null, branch: 0, index: 0 };
    await waitFor(() => expect(map.asked("addFunction")).toEqual([{ ...kill, place: before }]));
    await drag(option("Unit - Kill"), "dragstart");
    const other = within(screen.getByRole("group", { name: "Other" }));
    // An action is no condition.
    await drag(other.getByRole("region", { name: "Conditions" }), "dragover");
    await drag(other.getByRole("region", { name: "Conditions" }), "drop");
    expect(map.asked("addFunction")).toHaveLength(1);
    await drag(option("Unit - Kill"), "dragstart");
    await drag(other.getByRole("region", { name: "Actions" }), "dragover");
    await drag(other.getByRole("region", { name: "Actions" }), "drop");
    await waitFor(() =>
      expect(map.asked("addFunction").at(-1)).toEqual({ ...kill, trigger: 3, place: {} }),
    );
  });

  it("are all three kinds at once by a key, each of which goes to the list of its own", async () => {
    const { command, map } = await showCards(answers);
    await command("addFunction").run();
    const every = "Events, conditions and actions";
    await waitFor(() => expect(document.activeElement).toBe(box()));
    expect(listed(every)).toEqual([
      expect.stringMatching(/^Do Nothing\s*Action$/),
      expect.stringMatching(/^Map - Start\s*Event$/),
      expect.stringMatching(/^Unit - Create Units\s*Action$/),
      expect.stringMatching(/^Unit - Kill\s*Action$/),
    ]);
    shelf().getByText("Goes last in Start › Actions");
    await type("start");
    shelf().getByText("Goes last in Start › Events");
    await fireEvent.keyDown(box(), { key: "Enter" });
    await waitFor(() => expect(map.asked("addFunction")).toHaveLength(1));
    await type("kill");
    await fireEvent.keyDown(box(), { key: "Enter" });
    await waitFor(() => expect(map.asked("addFunction")).toHaveLength(2));
    expect(map.asked("addFunction")).toEqual([
      { trigger: 2, kind: "event", place: {}, name: "MapStart" },
      { trigger: 2, kind: "action", place: {}, name: "KillUnit" },
    ]);
    await type("nobody");
    shelf().getByText("Goes last in Start");
    await fireEvent.click(button("Events"));
    await type("");
    expect(listed("Events")).toEqual(["Map - Start"]);
    await fireEvent.click(button(every));
    expect(listed(every)).toHaveLength(4);
  });

  it("go nowhere while no trigger is selected, nor when the triggers cannot be edited", async () => {
    const { map } = await showCards(answers, { problem: "Its triggers are damaged." });
    expect(button("Add").disabled).toBe(true);
    await fireEvent.keyDown(box(), { key: "Enter" });
    expect(option("Unit - Kill").getAttribute("draggable")).toBe("false");
    expect(map.asked("addFunction")).toEqual([]);
  });
});
