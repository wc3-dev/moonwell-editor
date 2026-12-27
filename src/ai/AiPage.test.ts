// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import { sendTyped } from "../controls/index.ts";
import { file, goldOf, inMap, showAi, viewOf } from "./testing.ts";

afterEach(cleanup);

const part = async (name: string) => fireEvent.click(await screen.findByRole("treeitem", { name }));
/** The lines of the list on the stage; a select that opens has options too. */
const lines = () =>
  within(screen.getByRole("listbox"))
    .getAllByRole("option")
    .map((row) =>
      [...row.children]
        .map((cell) => cell.textContent?.trim())
        .filter(Boolean)
        .join(" "),
    );
const line = async (at: number, keys: { shiftKey?: boolean; ctrlKey?: boolean } = {}) =>
  fireEvent.click(screen.getAllByRole("option")[at] as HTMLElement, keys);
const chosen = () =>
  screen.getAllByRole("option").flatMap((row, at) => (row.ariaSelected === "true" ? [at] : []));
const button = (name: string) => screen.getByRole<HTMLButtonElement>("button", { name });
const pick = async (name: string, choice: string) => {
  const box = await screen.findByRole("combobox", { name });
  box.focus();
  await fireEvent.keyDown(box, { key: "Enter" });
  // jsdom has no sizes, so the list is hidden once it is placed.
  const option = await waitFor(() => {
    const options = screen.getAllByRole("option", { hidden: true });
    const found = options.find((each) => each.textContent?.trim() === choice);
    if (!found) throw new Error(`${name} has no ${choice}`);
    return found;
  });
  await fireEvent.pointerUp(option);
};
const type = async (name: string, value: string) => {
  await fireEvent.input(await screen.findByRole("textbox", { name }), { target: { value } });
  sendTyped();
};

/** Shows the building list of the file. */
async function showBuilds() {
  const shown = showAi();
  await part("Building 4");
  await waitFor(() => expect(lines()).toHaveLength(4));
  return shown;
}

describe("the contents", () => {
  it("have the AIs, and under the one picked its parts with its groups", async () => {
    showAi();
    await screen.findByRole("treeitem", { name: "Attack Waves 1" });
    const names = screen.getAllByRole("treeitem").map((row) => row.textContent?.trim());
    expect(names.map((name) => name?.replace(/\s+/g, " "))).toEqual([
      "Rush rush.wai",
      ...["General", "Heroes", "Building 4", "Harvesting 1", "Targets 1"],
      ...["Attack Groups 2", "All Units 2", "Few 0", "Attack Waves 1", "Conditions 2"],
      "Old In the map",
    ]);
  });

  it("go along their parts with the arrow keys, and on to the next AI", async () => {
    const { editor } = showAi();
    const tree = await screen.findByRole("tree");
    await part("Attack Waves 1");
    for (const _ of [1, 2]) await fireEvent.keyDown(tree, { key: "ArrowDown" });
    expect([editor.here.ai, editor.here.section]).toEqual([inMap.id, "general"]);
    await screen.findByText("It can only be looked at.");
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    await fireEvent.keyDown(tree, { key: "ArrowUp" });
    expect(editor.here.ai).toBe(file.id);
  });

  it("take another name for a group", async () => {
    const { ais, run } = showAi();
    await part("Few 0");
    expect(ais.unfolded).toEqual([]);
    run("rename");
    expect(ais.unfolded).toEqual(["contents"]);
    const box = await screen.findByRole("textbox", { name: "Name" });
    await fireEvent.input(box, { target: { value: "Many" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(ais.asked("setGroupName")).toEqual([{ index: 1, name: "Many" }]));
  });
});

describe("a list", () => {
  it("says what each line is, for which town and when", async () => {
    await showBuilds();
    await waitFor(() => expect(lines()[1]).toBe("2 Peasant 1 Any Town"));
    expect(lines()).toEqual([
      "1 Town Hall 1 Any Town",
      "2 Peasant 1 Any Town",
      "3 Peasant 2 Any Town Rich",
      "4 Expansion 1 Expansion 2 Integer Comparison (Gold) is 5",
    ]);
  });

  it("has several lines selected with Shift and Ctrl, and moves, copies and deletes them", async () => {
    const { ais, run, ready } = await showBuilds();
    expect(ready("deleteObject")).toBe(false);
    const place = { list: "builds", group: 0 };
    await line(1);
    await line(2, { shiftKey: true });
    expect(chosen()).toEqual([1, 2]);

    run("lineDown");
    await waitFor(() => expect(ais.asked("move")).toEqual([{ place, indexes: [1, 2], to: 4 }]));
    await waitFor(() => expect(chosen()).toEqual([2, 3]));
    expect(ready("lineDown")).toBe(false);

    await line(2, { ctrlKey: true });
    await line(0, { ctrlKey: true });
    expect(chosen()).toEqual([0, 3]);
    run("duplicateLine");
    await waitFor(() => expect(ais.asked("duplicate")).toEqual([{ place, indexes: [0, 3] }]));

    await line(3);
    run("deleteObject");
    await waitFor(() => expect(ais.asked("remove")).toEqual([{ place, indexes: [3] }]));
  });

  it("goes along its lines with the arrow keys, and selects more with Shift", async () => {
    await showBuilds();
    const list = screen.getByRole("listbox", { name: "Building" });
    const key = (name: string, shiftKey = false) =>
      fireEvent.keyDown(list, { key: name, shiftKey });
    await key("ArrowDown");
    await key("ArrowDown");
    expect(chosen()).toEqual([1]);
    await key("ArrowDown", true);
    await key("ArrowDown", true);
    expect(chosen()).toEqual([1, 2, 3]);
    await key("ArrowUp", true);
    expect(chosen()).toEqual([1, 2]);
    await key("Home");
    expect(chosen()).toEqual([0]);
    await key("End");
    expect(chosen()).toEqual([3]);
  });

  it("has nothing selected by an edit that ends once another list shows", async () => {
    const { editor } = await showBuilds();
    const { condition, lines: list } = editor;
    await line(1);
    const edits = [
      list.add(async () => {}),
      list.duplicate(),
      list.moveTo(0),
      list.remove(),
      condition.setFunction("GetBooleanAnd"),
    ];
    editor.show("conditions");
    await Promise.all(edits);
    expect([editor.here.lines, editor.here.parameter]).toEqual([[], null]);
  });

  it("opens a group with Enter, and has its units", async () => {
    showAi();
    await part("Attack Groups 2");
    await waitFor(() => expect(lines()[0]).toBe("1 All Units Footman, First Hero 1"));
    await line(0);
    await fireEvent.keyDown(screen.getByRole("listbox"), { key: "Enter" });
    await waitFor(() => expect(lines()).toEqual(["1 Footman 2–4", "2 First Hero All"]));
  });

  it.each(["add", "duplicate"] as const)(
    "of the groups stays when a new one has the number of the open one that was deleted: %s",
    async (how) => {
      const { ais, editor } = showAi();
      const group = (id: number, name: string) => ({ id, name, units: [], waves: 0 });
      const have = (groups: ReturnType<typeof group>[]) => () => {
        ais.change({ groups });
        return answered();
      };
      const all = group(0, "All Units");
      ais.change({ groups: [all, group(1, "Second")] });
      ais.answers.remove = have([all]);
      ais.answers.addGroup = have([all, group(1, "Untitled Attack Group")]);
      ais.answers.duplicate = have([all, group(1, "All Units")]);
      await part("Second 0");
      await waitFor(() => expect(editor.list).toBe("units"));
      await editor.removeGroup(1);
      await waitFor(() => expect(editor.list).toBe("groups"));

      if (how === "add") {
        await fireEvent.click(button("Add New Group"));
      } else {
        await line(0);
        await editor.lines.duplicate();
      }
      await waitFor(() => expect(editor.ai?.groups).toHaveLength(2));

      expect(editor.list).toBe("groups");
      await waitFor(() => expect(chosen()).toEqual([1]));
    },
  );

  it("of an AI that cannot be edited can be looked at", async () => {
    const { editor, ready } = showAi();
    await fireEvent.click(await screen.findByRole("treeitem", { name: "Old In the map" }));
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    await part("Building 4");
    await waitFor(() => expect(lines()).toHaveLength(4));
    await line(1);
    expect(editor.place).toBeNull();
    expect(ready("deleteObject")).toBe(false);
    expect(screen.getByRole("button", { name: "Type" })).toHaveProperty("disabled", true);
  });
});

describe("the shelf", () => {
  it("adds after the line selected, else at the end, and is there for a list only", async () => {
    const { ais, editor, subject } = await showBuilds();
    expect(subject.page.shelf).toBeDefined();
    await waitFor(() => button("Add Town Hall"));
    await line(0);
    await fireEvent.click(button("Add First Hero"));
    const town = -1;
    await waitFor(() =>
      expect(ais.asked("addBuild")).toEqual([
        { index: 1, line: { kind: "unit", code: "1HIA", town } },
      ]),
    );
    await waitFor(() => expect(chosen()).toEqual([1]));
    editor.lines.select([]);
    await fireEvent.click(button("Add Iron Forged Swords"));
    await waitFor(() =>
      expect(ais.asked("addBuild").at(-1)).toEqual({
        index: 4,
        line: { kind: "upgrade", code: "Rhme", town },
      }),
    );
    await part("General");
    expect(subject.page.shelf).toBeUndefined();
  });

  it("finds any object by what is typed", async () => {
    await showBuilds();
    const box = screen.getByRole("textbox", { name: "Find a unit, building or upgrade" });
    await fireEvent.input(box, { target: { value: "grunt" } });
    await waitFor(() => button("Add Grunt"));
    expect(screen.queryByRole("button", { name: "Add Town Hall" })).toBeNull();
    await fireEvent.input(box, { target: { value: "no such thing" } });
    await screen.findByText("Nothing matches.");
  });
});

describe("the inspector", () => {
  it("changes a line and keeps the rest of it", async () => {
    const { ais } = await showBuilds();
    await line(2);
    await pick("Town", "Main Town");
    await waitFor(() =>
      expect(ais.asked("setBuild")).toEqual([
        { index: 2, line: { kind: "unit", code: "hpea", town: 0 } },
      ]),
    );
    await pick("Condition", "Always");
    await waitFor(() =>
      expect(ais.asked("setWhen")).toEqual([
        { place: { list: "builds", group: 0 }, index: 2, condition: -1 },
      ]),
    );
  });

  it("has how the attacks go while no wave is selected, and the wave once one is", async () => {
    const { ais } = showAi();
    await part("Attack Waves 1");
    await type("First delay", "30");
    await waitFor(() => expect(ais.asked("setAttack")).toEqual([{ initialDelay: 30 }]));
    await line(0);
    await type("Delay after", "120");
    await waitFor(() =>
      expect(ais.asked("setWave")).toEqual([{ index: 0, line: { group: 7, delay: 120 } }]),
    );
  });

  it("keeps what was typed of a line when another value is set before the core has it", async () => {
    const { ais } = showAi();
    await part("Targets 1");
    await waitFor(() => expect(lines()).toHaveLength(1));
    await line(0);
    const box = await screen.findByRole("textbox", { name: "Strength from" });
    const flyers = screen.getByRole("checkbox", { name: "Camps with flyers too" });
    void fireEvent.input(box, { target: { value: "12" } });
    sendTyped();
    void fireEvent.click(flyers);
    const camp = { kind: "creepCamp", from: 12, to: 12 };
    await waitFor(() =>
      expect(ais.asked("setTarget")).toEqual([
        { index: 0, line: { ...camp, flyers: true } },
        { index: 0, line: { ...camp, flyers: false } },
      ]),
    );
    // The core's word goes from then on.
    await waitFor(() => expect(ais.core.names.at(-1)).toBe("ai.view"));
    await new Promise((done) => setTimeout(done, 20));
    await fireEvent.click(flyers);
    expect(ais.asked("setTarget").at(-1)).toEqual({
      index: 0,
      line: { kind: "creepCamp", from: 0, to: 9, flyers: false },
    });
  });

  it.each([
    ["Attack Groups 2", "setGroupName"],
    ["Conditions 2", "setConditionName"],
  ])("keeps the name when the box for it is emptied: %s", async (name, message) => {
    const { ais } = showAi();
    await part(name);
    await waitFor(() => expect(lines()).toHaveLength(2));
    await line(0);
    const box = await screen.findByRole("textbox", { name: "Name" });
    const before = (box as HTMLInputElement).value;
    await fireEvent.input(box, { target: { value: " " } });
    await fireEvent.keyDown(box, { key: "Enter" });
    expect(ais.asked(message)).toEqual([]);
    await waitFor(() => expect(box).toHaveProperty("value", before));
  });

  it("gives a target that becomes a creep camp the strength of a new one", async () => {
    const { ais } = showAi();
    const alliance = { kind: "alliance", from: 0, to: 0, flyers: false } as const;
    ais.change({ targets: viewOf(file).targets.map((target) => ({ ...target, line: alliance })) });
    await part("Targets 1");
    await waitFor(() => expect(lines()).toHaveLength(1));
    await line(0);
    await pick("Target", "Creep Camp");
    const asNew = { kind: "creepCamp", from: 0, to: 9, flyers: false };
    await waitFor(() => expect(ais.asked("setTarget")).toEqual([{ index: 0, line: asNew }]));
  });

  it("asks for the numbers that a quantity has", async () => {
    const { ais } = showAi();
    await part("All Units 2");
    await waitFor(() => expect(lines()).toHaveLength(2));
    await line(0);
    await screen.findByRole("textbox", { name: "At most" });
    await pick("Quantity", "All But");
    await waitFor(() =>
      expect(ais.asked("setUnit")).toEqual([
        { group: 0, index: 0, line: { code: "hfoo", min: -1, max: 4 } },
      ]),
    );
  });
});

describe("the conditions", () => {
  const conditions = { list: "conditions", group: 0 };

  async function showConditions() {
    const shown = showAi();
    await part("Conditions 2");
    await waitFor(() => expect(lines()).toHaveLength(2));
    return shown;
  }

  it("say what they ask, and take a name and another question", async () => {
    const { ais, run, ready } = await showConditions();
    expect(lines()).toEqual([
      "1 Rich Integer Comparison (Gold) is 500 1 line",
      "2 Later Always true 0 lines",
    ]);
    expect(ready("rename")).toBe(false);
    await line(1);
    run("rename");
    const box = await screen.findByRole("textbox", { name: "Name" });
    await waitFor(() => expect(document.activeElement).toBe(box));
    await type("Name", "Poor");
    await waitFor(() =>
      expect(ais.asked("setConditionName")).toEqual([{ index: 1, name: "Poor" }]),
    );
    await pick("Asks", "And");
    await waitFor(() =>
      expect(ais.asked("setFunction")).toEqual([
        { place: conditions, index: 1, name: "GetBooleanAnd" },
      ]),
    );
  });

  it("have their parameters a click away, and go back with Esc", async () => {
    const { ais, editor } = await showConditions();
    await line(0);
    const open = async () => fireEvent.click(await screen.findByRole("button", { name: "500" }));
    await open();
    await fireEvent.keyDown(await screen.findByRole("textbox", { name: "Value" }), {
      key: "Escape",
    });
    expect(editor.here.parameter).toBeNull();
    await waitFor(() => expect(document.activeElement?.textContent).toBe("500"));
    await open();
    const box = await screen.findByRole("textbox", { name: "Value" });
    await waitFor(() => expect(document.activeElement).toBe(box));
    await type("Value", "700");
    const at = { place: conditions, index: 0 };
    await waitFor(() =>
      expect(ais.asked("setParameter")).toEqual([
        { ...at, path: "0/p2", kind: "value", value: "700" },
      ]),
    );
    expect(ais.asked("choices")[0]).toEqual({ ...at, path: "0/p2" });

    // What the core refuses is said beside it.
    ais.answers.setParameter = () => refused("badTriggerValue", "That is no number.");
    await type("Value", "x");
    expect((await screen.findByRole("alert")).textContent).toBe("That is no number.");
  });

  it("are added from the shelf, with the name to type first", async () => {
    const { ais, editor } = await showConditions();
    ais.answers.addCondition = () => {
      const now = ais.views[0]?.conditions ?? [];
      const added = { id: 5, name: "New", asks: goldOf("0"), uses: 0 };
      ais.change({ conditions: [...now, added] });
      return answered();
    };
    await fireEvent.click(await screen.findByRole("button", { name: "Add Integer Comparison" }));
    await waitFor(() =>
      expect(ais.asked("addCondition")).toEqual([{ index: 2, name: "OperatorCompareInteger" }]),
    );
    await waitFor(() => expect(chosen()).toEqual([2]));
    expect(editor.here.parameter).toBe("p0");
    const box = await screen.findByRole("textbox", { name: "Name" });
    await waitFor(() => expect(document.activeElement).toBe(box));
  });

  it("are asked about before one goes that lines have", async () => {
    const { ais, run } = await showConditions();
    await line(0);
    run("deleteObject");
    const dialog = within(await screen.findByRole("dialog"));
    dialog.getByText("1 line has this condition. It counts always afterwards.");
    expect(ais.asked("remove")).toEqual([]);
    await fireEvent.click(dialog.getByRole("button", { name: "Delete" }));
    await waitFor(() => expect(ais.asked("remove")).toEqual([{ place: conditions, indexes: [0] }]));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await line(1);
    run("deleteObject");
    await waitFor(() => expect(ais.asked("remove")).toHaveLength(2));
  });

  it("of a line's own are edited with the line", async () => {
    const { ais } = await showBuilds();
    await line(2);
    // What the condition with a name asks is only said.
    await screen.findByText("Integer Comparison (Gold) is 500");
    await pick("Condition", "Custom");
    const place = { list: "builds", group: 0 };
    await waitFor(() => expect(ais.asked("setWhen")).toEqual([{ place, index: 2, condition: -2 }]));
    await line(3);
    await fireEvent.click(await screen.findByRole("button", { name: "(Gold)" }));
    await fireEvent.click(
      await screen.findByRole("option", { name: "Resources - Current Lumber Amount" }),
    );
    await waitFor(() =>
      expect(ais.asked("setParameter")).toEqual([
        { place, index: 3, path: "0/p0", kind: "function", value: "GetWood" },
      ]),
    );
  });
});

describe("the AI itself", () => {
  it("has its options, and asks before it gets another race", async () => {
    const { ais } = showAi();
    const melee = await screen.findByRole("checkbox", { name: "Melee" });
    await fireEvent.click(melee);
    await waitFor(() => expect(ais.asked("setOption")).toEqual([{ option: "melee", on: false }]));
    await pick("Race", "Orc");
    const dialog = within(await screen.findByRole("dialog"));
    expect(ais.asked("setRace")).toEqual([]);
    await fireEvent.click(dialog.getByRole("button", { name: "Change Race" }));
    await waitFor(() => expect(ais.asked("setRace")).toEqual([{ race: "orc" }]));
  });

  it("has a chance for each order of its heroes, and a skill for each level", async () => {
    const { ais } = showAi();
    await part("Heroes");
    await screen.findAllByText("Holy Light");
    await type("Chance of Paladin, None, None", "70");
    await waitFor(() => expect(ais.asked("setChance")).toEqual([{ order: 0, chance: 70 }]));
    await pick("Paladin, Second Hero, level 3", "Divine Shield");
    await waitFor(() =>
      expect(ais.asked("setSkill")).toEqual([{ hero: 0, place: 1, level: 2, code: "AHds" }]),
    );
  });

  it("offers each ability of a hero once, also when the map has one twice", async () => {
    const { ais } = showAi();
    const heroes = viewOf(file).heroes.map((hero) => ({
      ...hero,
      abilities: [...hero.abilities, ...hero.abilities],
    }));
    ais.change({ heroes });
    await part("Heroes");
    const box = await screen.findByRole("combobox", { name: "Paladin, First Hero, level 1" });
    await fireEvent.keyDown(box, { key: "Enter" });
    expect(await screen.findAllByRole("option", { hidden: true })).toHaveLength(2);
  });

  it("goes into the map, and asks before it replaces one there", async () => {
    const { ais, editor, ready } = showAi();
    await screen.findByRole("treeitem", { name: "General" });
    ais.answers.addToMap = ({ replace }: { replace: boolean }) =>
      replace ? answered(inMap.id) : refused("pathTaken");
    await fireEvent.click(button("Add to Map"));
    await fireEvent.click(await screen.findByRole("button", { name: "Replace" }));
    await waitFor(() => expect(editor.entry?.id).toBe(inMap.id));
    expect(ais.asked("addToMap")).toEqual([{ replace: false }, { replace: true }]);
    expect(ready("addAi")).toBe(false);
  });

  it("is the one that is edited while another one loads", async () => {
    const { ais, editor } = await showBuilds();
    const ids = (message: string) =>
      ais.core.asked
        .filter(({ command }) => command === `ai.${message}`)
        .map(({ args }) => (args as { id: string }).id);
    ais.change(viewOf({ ...inMap, problem: null }), 1);
    await waitFor(() => expect(editor.entries?.[1]?.problem).toBeNull());

    editor.show("builds", null, inMap.id);
    expect([editor.entry?.id, editor.ai?.entry.id]).toEqual([inMap.id, file.id]);
    editor.lines.select([3]);
    await editor.lines.remove();
    expect(ids("remove")).toEqual([file.id]);
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    // What is selected in the other one stays.
    expect(editor.here.lines).toEqual([3]);
    await editor.lines.remove();
    expect(ids("remove")).toEqual([file.id, inMap.id]);
  });

  it("can only be looked at until one that can be edited shows", async () => {
    const { ais, editor } = showAi();
    await screen.findByRole("treeitem", { name: "General" });
    ais.views.reverse();
    ais.open("B");
    // What another map had is not to be seen.
    expect(editor.ai).toBeNull();
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    editor.show("builds", null, file.id);
    expect([editor.readOnly, editor.place]).toEqual([true, null]);
    await waitFor(() => expect(editor.readOnly).toBe(false));
  });

  /** Shows an AI in the map that can be edited. */
  async function showInMap() {
    const shown = showAi();
    const entry = { ...inMap, problem: null };
    shown.ais.change(viewOf(entry), 1);
    shown.editor.show("general", null, entry.id);
    await waitFor(() => expect(shown.editor.ai?.entry.inMap).toBe(true));
    return { ...shown, entry };
  }

  it("in the map has its script, and what starts it", async () => {
    const { ais, editor } = await showInMap();
    await screen.findByText("war3mapImported\\old.ai");
    await screen.findByText("Nothing starts it yet");
    expect(screen.queryByRole("button", { name: "Make Script" })).toBeNull();
    expect(editor.readOnly).toBe(false);

    const path = "war3mapImported\\old.ai";
    ais.starters = ["Melee Start"];
    ais.change({ script: { path, state: "old", problem: "A parameter has no value." } }, 1);
    await screen.findByText(/from before the last edits\. A parameter has no value\./);
    expect(screen.queryByRole("button", { name: "Make Script" })).toBeNull();

    ais.change({ script: { path, state: "other", problem: null } }, 1);
    await fireEvent.click(await screen.findByRole("button", { name: "Make Script" }));
    expect(ais.asked("writeScript")).toHaveLength(1);

    ais.change({ script: { path, state: "other", problem: "A parameter has no value." } }, 1);
    await screen.findByText(/edits leave it as it is\. A parameter has no value\./);
    expect(screen.queryByRole("button", { name: "Make Script" })).toBeNull();
  });

  it("in the map can have another path, and keeps its own when that is refused", async () => {
    const { ais, editor } = await showInMap();
    ais.answers.setPath = () => refused("pathTaken", "It is taken.");
    await type("File", "ais\\two.wai");
    await waitFor(() => expect(ais.said).toEqual([{ text: "It is taken.", warn: true }]));
    expect(ais.asked("setPath")).toEqual([{ path: "ais\\two.wai" }]);
    expect(editor.entry?.id).toBe(inMap.id);
  });

  it("is asked about before it leaves the map when something starts it", async () => {
    const { ais, editor, entry } = await showInMap();
    ais.starters = ["Melee Start"];
    await editor.files.removeFromMap(entry);
    await screen.findByText(/finds none afterwards: Melee Start/);
    expect(ais.asked("removeFromMap")).toEqual([]);
    await fireEvent.click(button("Remove from Map"));
    await waitFor(() => expect(ais.asked("removeFromMap")).toHaveLength(1));

    ais.starters = [];
    await editor.files.removeFromMap(entry);
    expect(ais.asked("removeFromMap")).toHaveLength(2);
  });

  it("stays in a map that is opened while it is asked what starts it", async () => {
    const { ais, editor, entry } = await showInMap();
    for (const starters of [[], ["Melee Start"]]) {
      ais.starters = starters;
      const removing = editor.files.removeFromMap(entry);
      ais.open(`Another ${starters.length}`);
      await removing;
      expect([ais.asked("removeFromMap"), editor.here.removing]).toEqual([[], null]);
    }
  });

  it("shows once its file is opened", async () => {
    const { ais, editor } = showAi();
    ais.answers.open = () => answered(inMap.id);
    await screen.findByRole("treeitem", { name: "General" });
    await fireEvent.click(button("Open AI File"));
    await waitFor(() => expect(editor.here.ai).toBe(inMap.id));
  });

  it("is asked about before it is closed with changes, and says any other refusal", async () => {
    const { ais, editor } = showAi();
    await screen.findByRole("treeitem", { name: "General" });
    ais.answers.close = ({ discard }: { discard: boolean }) =>
      discard ? answered() : refused("aiUnsaved");
    await editor.files.close(file);
    await fireEvent.click(await screen.findByRole("button", { name: "Close Without Saving" }));
    await waitFor(() =>
      expect(ais.asked("close")).toEqual([{ discard: false }, { discard: true }]),
    );
    ais.answers.close = () => refused("noAi", "It is gone.");
    await editor.files.close(file);
    expect(ais.said).toEqual([{ text: "It is gone.", warn: true }]);
  });
});
