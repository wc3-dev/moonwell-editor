// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { AiView } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { type Place, sendTyped } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import { parameterOf } from "../functions/testing.ts";
import { settings } from "../settings/index.ts";
import { file, goldOf, inMap, showAi, viewOf } from "./testing.ts";

afterEach(() => {
  cleanup();
  settings.confirm = true;
});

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

/** jsdom has no sizes: here a row is far above the view until something scrolls to it. */
function scrollAway(row: HTMLElement) {
  let bottom = -1000;
  row.getBoundingClientRect = () => ({ left: 0, bottom }) as DOMRect;
  row.scrollIntoView = () => {
    bottom = 24;
  };
}

const longEnough = (time: number) => new Promise((done) => setTimeout(done, time));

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
    expect([editor.entry?.id, editor.section]).toEqual([inMap.id, "general"]);
    await screen.findByText("It can only be looked at.");
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    await fireEvent.keyDown(tree, { key: "ArrowUp" });
    expect(editor.entry?.id).toBe(file.id);
  });

  it("go past an AI that cannot be read with the arrow keys", async () => {
    const { ais, editor } = showAi();
    const broken = {
      ...inMap,
      id: "war3mapImported\\broken.wai",
      name: "",
      problem: "No AI.",
    };
    const third = { ...inMap, id: "war3mapImported\\third.wai", name: "Third" };
    ais.views = [viewOf(file), viewOf(broken), viewOf(third)];
    ais.answers.view = ({ id }: { id: string }) => {
      const view = ais.views.find(({ entry }) => entry.id === id && id !== broken.id);
      return view ? answered(view) : refused("aiUnreadable", "No AI.");
    };
    ais.change();
    await part("broken.wai In the map");
    await screen.findByText("No AI.");
    const tree = screen.getByRole("tree");
    const selected = () => within(tree).getByRole("treeitem", { selected: true }).textContent;
    expect(selected()).toContain("broken.wai");
    await fireEvent.keyDown(tree, { key: "ArrowDown" });
    expect(editor.entry?.id).toBe(third.id);
    editor.show("general", null, broken.id);
    await fireEvent.keyDown(tree, { key: "ArrowUp" });
    expect(editor.entry?.id).toBe(file.id);
  });

  it("go to their first and their last row with Home and End", async () => {
    const { editor } = showAi();
    await part("Few 0");
    const tree = screen.getByRole("tree");
    const names = screen.getAllByRole("treeitem");
    await fireEvent.keyDown(tree, { key: "Home" });
    expect([editor.section, editor.entry?.id]).toEqual(["general", file.id]);
    await fireEvent.keyDown(tree, { key: "End" });
    expect(names.at(-1)?.textContent).toContain(editor.entry?.name);
  });

  it("open the menu of a group by the key where its row is in sight", async () => {
    const { editor } = showAi();
    await part("Few 0");
    scrollAway(screen.getByRole("treeitem", { name: "Few 0" }));
    await fireEvent.contextMenu(screen.getByRole("tree"));
    expect(editor.here.menu?.at).toEqual({ x: 28, y: 24 });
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
    expect([editor.lines.chosen, editor.here.parameter]).toEqual([[], null]);
  });

  it("opens a group with Enter, and has its units and the keys", async () => {
    const { ais } = showAi();
    await part("Attack Groups 2");
    await waitFor(() => expect(lines()[0]).toBe("1 All Units Footman, First Hero 1"));
    await line(0);
    await fireEvent.keyDown(screen.getByRole("listbox"), { key: "Enter" });
    await waitFor(() => expect(lines()).toEqual(["1 Footman 2–4", "2 First Hero All"]));
    const focused = () => document.activeElement?.ariaLabel;
    await waitFor(() => expect(focused()).toBe("All Units"));
    // As after an undo of what made the group.
    ais.change({ groups: viewOf(file).groups.slice(1) });
    await screen.findByRole("listbox", { name: "Attack Groups" });
    await waitFor(() => expect(focused()).toBe("Attack Groups"));
  });

  it("leaves the keys to the contents when a part is picked there", async () => {
    await showBuilds();
    await part("Attack Waves 1");
    await screen.findByRole("listbox", { name: "Attack Waves" });
    expect(document.activeElement?.role).toBe("tree");
  });

  it("lets go of the lines selected with Esc", async () => {
    showAi();
    await part("Attack Waves 1");
    await waitFor(() => expect(lines()).toHaveLength(1));
    await line(0);
    await fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    expect(chosen()).toEqual([]);
    await screen.findByRole("textbox", { name: "First delay" });
  });

  it("keeps the lines selected while Esc closes something else first", async () => {
    const { editor } = await showBuilds();
    await fireEvent.contextMenu(screen.getAllByRole("option")[1] as HTMLElement);
    const esc = (on: Element) => fireEvent.keyDown(on, { key: "Escape" });
    await esc(await screen.findByRole("menu"));
    await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());
    expect(editor.lines.chosen).toEqual([1]);

    const town = await screen.findByRole("combobox", { name: "Town" });
    await fireEvent.keyDown(town, { key: "Enter" });
    await waitFor(() => expect(town.ariaExpanded).toBe("true"));
    await esc(document.activeElement ?? town);
    await waitFor(() => expect(town.ariaExpanded).toBe("false"));
    expect(editor.lines.chosen).toEqual([1]);

    await fireEvent.click(button("Type"));
    await screen.findByRole("dialog");
    await esc(document.activeElement as Element);
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(editor.lines.chosen).toEqual([1]);

    // Of a condition the parameter that is open goes first.
    await line(3);
    await fireEvent.click(await screen.findByRole("button", { name: "(Gold)" }));
    expect(editor.condition.parameter).not.toBeNull();
    await esc(screen.getByRole("listbox", { name: "Building" }));
    expect([editor.condition.parameter, editor.lines.chosen]).toEqual([null, [3]]);
    await esc(screen.getByRole("listbox", { name: "Building" }));
    expect(editor.lines.chosen).toEqual([]);
  });

  it("goes along with what Shift and a key select", async () => {
    const seen: number[] = [];
    const scroll = vi.spyOn(Element.prototype, "scrollIntoView");
    scroll.mockImplementation(function (this: Element) {
      seen.push(screen.queryAllByRole("option").indexOf(this as HTMLElement));
    });
    await showBuilds();
    const list = screen.getByRole("listbox");
    await fireEvent.keyDown(list, { key: "ArrowDown" });
    await fireEvent.keyDown(list, { key: "End", shiftKey: true });
    expect(chosen()).toEqual([0, 1, 2, 3]);
    expect(seen.at(-1)).toBe(3);
    // A line that Ctrl adds is where the user is, too.
    await line(1);
    await line(3, { ctrlKey: true });
    expect(seen.at(-1)).toBe(3);
    scroll.mockRestore();
  });

  it("goes along its lines with the arrow keys after one was dragged", async () => {
    await showBuilds();
    const [first, , , last] = screen.getAllByRole("option") as HTMLElement[];
    // The mouse button gives the row the focus, and no click follows a drag.
    first?.focus();
    await fireEvent.dragStart(first as HTMLElement);
    await fireEvent.dragOver(last as HTMLElement, { clientY: 5 });
    await fireEvent.drop(last as HTMLElement);
    await fireEvent.dragEnd(first as HTMLElement);
    await waitFor(() => expect(chosen()).toEqual([3]));
    await fireEvent.keyDown(document.activeElement as Element, { key: "ArrowUp" });
    expect(chosen()).toEqual([2]);
  });

  it("drags a line without a text that a box would take", async () => {
    await showBuilds();
    const [first] = screen.getAllByRole("option") as HTMLElement[];
    const held = new Map<string, string>();
    const dataTransfer = { setData: (type: string, data: string) => held.set(type, data) };
    await fireEvent.dragStart(first as HTMLElement, { dataTransfer });
    expect([...held]).toEqual([["application/x-moonwell-ai-line", ""]]);
  });

  it("moves a line to where its mark is when it is dropped under the last one", async () => {
    const { ais } = await showBuilds();
    const list = screen.getByRole("listbox");
    const [first, , , last] = screen.getAllByRole("option") as HTMLElement[];
    const isMarked = () => last?.className.includes("shadow");
    await fireEvent.dragStart(first as HTMLElement);
    await fireEvent.dragOver(last as HTMLElement, { clientY: 5 });
    expect(isMarked()).toBe(true);
    // Out of the list and back into the room under its lines.
    await fireEvent.dragLeave(list, { relatedTarget: document.body });
    expect(isMarked()).toBe(false);
    await fireEvent.dragOver(list);
    expect(isMarked()).toBe(true);
    await fireEvent.drop(list);
    const moved = { place: { list: "builds", group: 0 }, indexes: [0], to: 4 };
    await waitFor(() => expect(ais.asked("move")).toEqual([moved]));
  });

  it("opens its menu by the key where the line is in sight", async () => {
    const { editor } = await showBuilds();
    await line(0);
    scrollAway(screen.getAllByRole("option")[0] as HTMLElement);
    await fireEvent.contextMenu(screen.getByRole("listbox"));
    expect(editor.here.menu?.at).toEqual({ x: 48, y: 24 });
  });

  it("has no menu open when the page is shown again", async () => {
    const { subject } = await showBuilds();
    await fireEvent.contextMenu(screen.getAllByRole("option")[1] as HTMLElement);
    await screen.findByRole("menu");
    // Another page, and back.
    cleanup();
    showPage(subject.page);
    await screen.findByRole("listbox", { name: "Building" });
    expect(screen.queryByRole("menu")).toBeNull();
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

describe("the lines selected", () => {
  it("are none when an undo takes the AI away", async () => {
    const { ais, editor } = showAi();
    ais.change(viewOf({ ...inMap, problem: null }), 1);
    await waitFor(() => expect(editor.entries?.[1]?.problem).toBeNull());
    editor.show("builds", null, inMap.id);
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    editor.lines.select([2]);
    const { views } = ais;
    ais.views = views.slice(0, 1);
    ais.change();
    await waitFor(() => expect(editor.ai?.entry.id).toBe(file.id));
    expect([editor.lines.chosen, editor.section]).toEqual([[], "general"]);
    // A redo brings it back, as it was left.
    ais.views = views;
    ais.change();
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    expect([editor.lines.chosen, editor.section]).toEqual([[2], "builds"]);
  });

  it("are none when an undo takes the open group away", async () => {
    const { ais } = showAi();
    const [all, few] = viewOf(file).groups as [AiView["groups"][0], AiView["groups"][0]];
    ais.change({ groups: [all, { ...few, units: all.units }] });
    await part("Few 2");
    await waitFor(() => expect(lines()).toHaveLength(2));
    await line(0);
    ais.change({ groups: [all] });
    await screen.findByRole("listbox", { name: "Attack Groups" });
    expect(chosen()).toEqual([]);
  });

  it("go along when an undo puts them back, and are let go when it takes them away", async () => {
    const { ais, run } = await showBuilds();
    const { builds } = viewOf(file);
    const [hall, peasant, ...rest] = builds as [AiView["builds"][0], AiView["builds"][0]];
    ais.answers.move = () => {
      ais.change({ builds: [peasant, hall, ...rest] });
      return answered();
    };
    await line(0);
    run("lineDown");
    await waitFor(() => expect(chosen()).toEqual([1]));
    ais.change({ builds });
    await waitFor(() => expect(lines()[0]).toContain("Town Hall"));
    expect(chosen()).toEqual([0]);
    await fireEvent.keyDown(screen.getByRole("listbox"), { key: "ArrowDown" });
    expect(chosen()).toEqual([1]);
    ais.change({ builds: [hall, ...rest] });
    await waitFor(() => expect(lines()).toHaveLength(3));
    expect(chosen()).toEqual([]);
  });

  it("move no other line when the key is pressed again before the first step shows", async () => {
    const { ais, editor } = await showBuilds();
    await line(0);
    // What the key does. Both have ended once the first step shows.
    await Promise.all([editor.lines.moveBy(1), editor.lines.moveBy(1)]);
    expect(ais.asked("move")).toEqual([
      { place: { list: "builds", group: 0 }, indexes: [0], to: 2 },
    ]);
    await editor.lines.moveBy(1);
    expect(ais.asked("move")).toHaveLength(2);
  });

  it("are those that a delete takes when it comes before their move shows", async () => {
    const { ais, run } = await showBuilds();
    await line(0);
    run("lineDown");
    run("deleteObject");
    const place = { list: "builds", group: 0 };
    await waitFor(() => expect(ais.asked("remove")).toEqual([{ place, indexes: [1] }]));
  });

  it("stay when the user goes elsewhere before a delete has its turn", async () => {
    const { ais, editor, run } = await showBuilds();
    await line(0);
    run("lineDown");
    run("deleteObject");
    editor.show("waves");
    editor.lines.select([0]);
    await longEnough(100);
    expect(ais.asked("remove")).toEqual([]);
    expect(editor.lines.chosen).toEqual([0]);
  });

  type Added = { index: number; line: { code: string } };

  it("come in the order in which they were added", async () => {
    const { ais } = await showBuilds();
    await waitFor(() => button("Add Town Hall"));
    ais.answers.addBuild = ({ index, line }: Added) => {
      const { builds } = ais.views[0] as AiView;
      const added = { ...builds[1], line: { ...builds[1]?.line, code: line.code } };
      ais.change({ builds: builds.toSpliced(index, 0, added as AiView["builds"][0]) });
      return answered();
    };
    void fireEvent.click(button("Add Town Hall"));
    void fireEvent.click(button("Add Peasant"));
    await waitFor(() => expect(ais.asked("addBuild")).toHaveLength(2));
    expect((ais.asked("addBuild") as Added[]).map(({ index }) => index)).toEqual([4, 5]);
  });

  /** Shows two waves with the first one selected, and clicks the arrow beside its delay five times. */
  async function fiveMore() {
    const shown = showAi();
    const wave = (group: number) => ({ line: { group, delay: 90 }, repeated: true });
    shown.ais.change({ waves: [wave(7), wave(3)] });
    await part("Attack Waves 2");
    await waitFor(() => expect(lines()).toHaveLength(2));
    await line(0);
    const box = await screen.findByRole("textbox", { name: "Delay after" });
    const more = within(box.parentElement as HTMLElement).getByRole("button", { name: "One more" });
    for (let press = 0; press < 5; press++) {
      await fireEvent.pointerDown(more);
      await fireEvent.click(more);
    }
    expect(box).toHaveProperty("value", "95");
    const edits = () => shown.ais.core.names.filter((name) => /set|duplicate|remove/.test(name));
    return { ...shown, edits, rest: [wave(3)] };
  }

  it("get a number set with its arrows when a key goes to the next line", async () => {
    const { ais } = await fiveMore();
    await fireEvent.keyDown(screen.getByRole("listbox"), { key: "ArrowDown" });
    await longEnough(500);
    expect(ais.asked("setWave")).toEqual([{ index: 0, line: { group: 7, delay: 95 } }]);
  });

  it("get a number set with its arrows before they are copied", async () => {
    const { edits, run } = await fiveMore();
    run("duplicateLine");
    await longEnough(500);
    expect(edits()).toEqual(["ai.setWave", "ai.duplicate"]);
  });

  it("leave no number to another line when they are deleted", async () => {
    const { ais, edits, rest, run } = await fiveMore();
    ais.answers.remove = () => {
      ais.change({ waves: rest });
      return answered();
    };
    run("deleteObject");
    await longEnough(500);
    expect(edits()).toEqual(["ai.setWave", "ai.remove"]);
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
  const inspector = () => within(screen.getByRole("complementary", { name: "Values" }));
  const inHead = (name: string) => inspector().getByRole<HTMLButtonElement>("button", { name });

  it("has at its top what is done with the lines selected", async () => {
    const { ais } = await showBuilds();
    expect(inspector().queryByRole("button", { name: "Delete" })).toBeNull();
    const place = { list: "builds", group: 0 };
    await line(0);
    inspector().getByText("Line 1");
    expect(inHead("Move Up").disabled).toBe(true);
    await fireEvent.click(inHead("Move Down"));
    await waitFor(() => expect(ais.asked("move")).toEqual([{ place, indexes: [0], to: 2 }]));
    await waitFor(() => expect(chosen()).toEqual([1]));

    await line(2, { shiftKey: true });
    inspector().getByText("2 lines");
    await fireEvent.click(inHead("Duplicate"));
    await waitFor(() => expect(ais.asked("duplicate")).toEqual([{ place, indexes: [1, 2] }]));
    await line(3);
    await fireEvent.click(inHead("Delete"));
    await waitFor(() => expect(ais.asked("remove")).toEqual([{ place, indexes: [3] }]));
  });

  it("does nothing with the lines of an AI that cannot be edited", async () => {
    const { editor } = showAi();
    await fireEvent.click(await screen.findByRole("treeitem", { name: "Old In the map" }));
    await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
    await part("Building 4");
    await waitFor(() => expect(lines()).toHaveLength(4));
    await line(1);
    inspector().getByText("Line 2");
    expect(inspector().queryByRole("button", { name: "Delete" })).toBeNull();
  });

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
    const flyers = button("Include camps with flyers");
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
      expect(ais.asked("setParameter")).toMatchObject([
        { ...at, path: "0/p2", kind: "value", value: "700" },
      ]),
    );
    expect(ais.asked("choices")[0]).toEqual({ ...at, path: "0/p2" });

    // What the core refuses is said beside it.
    ais.answers.setParameter = () => refused("badTriggerValue", "That is no number.");
    await type("Value", "x");
    expect((await screen.findByRole("alert")).textContent).toBe("That is no number.");
    expect(ais.said).toEqual([]);

    // Or in the status bar, once another line was clicked.
    await fireEvent.input(screen.getByRole("textbox", { name: "Value" }), {
      target: { value: "y" },
    });
    sendTyped();
    await line(1);
    await waitFor(() => expect(ais.said).toEqual([{ text: "That is no number.", warn: true }]));
  });

  it("stay at a parameter whose function an undo took away, once another is picked there", async () => {
    const { ais, editor } = await showConditions();
    const inside = parameterOf("0/p0/p0", { name: "Of", text: "Player" });
    const asks = goldOf("500");
    const [, first] = asks.sentence;
    const held = first?.parameter?.function;
    if (!first?.parameter || !held) throw new Error("It has no function.");
    const more = { ...held, sentence: [{ text: "Player", parameter: inside }] };
    const parameter = { ...first.parameter, function: more };
    const sentence = asks.sentence.map((each) => (each === first ? { ...each, parameter } : each));
    const rich = { id: 4, name: "Rich", uses: 1 };
    const conditions = (now: typeof asks) => ({ conditions: [{ ...rich, asks: now }] });
    ais.change(conditions({ ...asks, sentence }));
    await waitFor(() => expect(lines()).toHaveLength(1));
    await line(0);
    editor.condition.openParameter("0/p0/p0");
    ais.change(conditions(asks));
    await waitFor(() => expect(editor.condition.parameter?.held.path).toBe("0/p0"));
    ais.answers.setParameter = () => {
      ais.change(conditions({ ...asks, sentence }));
      return answered();
    };
    await fireEvent.click(
      await screen.findByRole("option", { name: "Resources - Current Lumber Amount" }),
    );
    await waitFor(() => expect(ais.asked("setParameter")).toMatchObject([{ path: "0/p0" }]));
    await new Promise((done) => setTimeout(done, 20));
    expect(editor.condition.parameter?.held.path).toBe("0/p0");
  });

  it("that a line has are asked about, unless the settings have it ask nothing", async () => {
    const { ais, editor } = await showConditions();
    ais.answers.remove = () => answered();
    await line(0);
    await editor.lines.remove();
    expect([editor.here.deleting, ais.asked("remove").length]).toEqual([true, 0]);
    settings.confirm = false;
    await editor.lines.remove();
    expect([editor.here.deleting, ais.asked("remove").length]).toEqual([false, 1]);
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
      expect(ais.asked("setParameter")).toMatchObject([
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

  it("says that a custom one keeps its attacks too", async () => {
    showAi();
    await pick("Race", "Orc");
    const orc = await screen.findByText(/becomes that of a new Orc AI/);
    expect(orc.textContent).toContain("conditions and targets");
    await fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    await pick("Race", "Custom");
    const custom = await screen.findByText(/becomes that of a new Custom AI/);
    expect(custom.textContent).toContain("targets and attacks");
  });

  it("gets another race without a question when the settings have it ask nothing", async () => {
    settings.confirm = false;
    const { ais, editor } = showAi();
    await pick("Race", "Orc");
    await waitFor(() => expect(ais.asked("setRace")).toEqual([{ race: "orc" }]));
    expect(editor.here.race).toBeNull();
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

  it("can be closed or taken from the map without a right click", async () => {
    const { ais, editor, run, ready } = showAi();
    await screen.findByRole("treeitem", { name: "General" });
    expect([ready("closeAi"), ready("removeAi")]).toEqual([true, false]);
    run("closeAi");
    await waitFor(() => expect(ais.asked("close")).toEqual([{ discard: false }]));
    await part("Old In the map");
    await waitFor(() => expect(editor.entry?.id).toBe(inMap.id));
    expect([ready("closeAi"), ready("removeAi")]).toEqual([false, true]);
    run("removeAi");
    await waitFor(() => expect(ais.asked("removeFromMap")).toHaveLength(1));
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
    // Line 3 was the other one's.
    expect(editor.lines.chosen).toEqual([]);
    editor.lines.select([3]);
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

  it("leaves the map without a question when the settings have it ask nothing", async () => {
    const { ais, editor, entry } = await showInMap();
    ais.starters = ["Melee Start"];
    settings.confirm = false;
    await editor.files.removeFromMap(entry);
    expect(editor.here.removing).toBeNull();
    expect(ais.asked("removeFromMap")).toHaveLength(1);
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
    await waitFor(() => expect(editor.entry?.id).toBe(inMap.id));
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

  it("is closed without a question when the settings have it ask nothing", async () => {
    settings.confirm = false;
    const { ais, editor } = showAi();
    await editor.files.close(file);
    expect(ais.asked("close")).toEqual([{ discard: true }]);
  });
});

describe("an AI that gets another path", () => {
  const before = viewOf({ ...inMap, problem: null });
  const after = viewOf({ ...before.entry, id: "war3mapImported\\raid.wai" });

  /** Two AIs that can be edited. The second one is open. */
  async function showSecond() {
    const shown = showAi();
    const { ais, editor } = shown;
    const places: Place[] = [];
    ais.shell.visit = (place) => void places.push(place);
    ais.change(before, 1);
    await waitFor(() => expect(editor.entries?.[1]?.problem).toBeNull());
    editor.show("builds", null, before.entry.id);
    await waitFor(() => expect(editor.ai?.entry.id).toBe(before.entry.id));
    ais.answers.setPath = () => {
      ais.change(after, 1);
      return answered(after.entry.id);
    };
    return { ...shown, places };
  }

  it("stays open with its lines, and so it does when an undo gives it the old one back", async () => {
    const { ais, editor } = await showSecond();
    editor.lines.select([2]);
    await editor.files.setPath(after.entry.id);
    expect([editor.entry?.id, editor.section]).toEqual([after.entry.id, "builds"]);
    ais.change(before, 1);
    await waitFor(() => expect(editor.entries?.[1]?.id).toBe(before.entry.id));
    expect([editor.entry?.id, editor.lines.chosen]).toEqual([before.entry.id, [2]]);
  });

  it("stays open when that happens on another page", async () => {
    const { ais, editor, subject } = await showSecond();
    cleanup();
    ais.change(after, 1);
    showPage(subject.page);
    await waitFor(() => expect(editor.ai?.entry.id).toBe(after.entry.id));
    expect(editor.section).toBe("builds");
  });

  it("is where Back leads, also once a new one has its old path", async () => {
    const { ais, editor, places } = await showSecond();
    await editor.files.setPath(after.entry.id);
    ais.views = [...ais.views, viewOf({ ...before.entry, name: "New" })];
    ais.change();
    editor.show("general", null, file.id);
    await waitFor(() => expect(editor.entries).toHaveLength(3));
    editor.show("waves", null, before.entry.id);
    expect(places.map((place) => place.name())).toEqual([
      "Old · Building",
      "Rush · General",
      "New · Attack Waves",
    ]);
    expect(new Set(places.map(({ key }) => key)).size).toBe(3);
    places[0]?.show();
    expect([editor.entry?.id, editor.section]).toEqual([after.entry.id, "builds"]);
  });

  it("is no place to go back to once it is gone", async () => {
    const { ais, editor, places } = await showSecond();
    expect(places[0]?.there?.()).toBe(true);
    ais.views = ais.views.slice(0, 1);
    ais.change();
    await waitFor(() => expect(editor.entries).toHaveLength(1));
    expect(places[0]?.there?.()).toBe(false);
  });

  it("does not come back when another one was clicked meanwhile", async () => {
    const { editor } = await showSecond();
    await part("General");
    const box = await screen.findByRole("textbox", { name: "File" });
    await fireEvent.input(box, { target: { value: after.entry.id } });
    await part("Rush rush.wai");
    await waitFor(() => expect(editor.entries?.[1]?.id).toBe(after.entry.id));
    await longEnough(50);
    expect(editor.entry?.id).toBe(file.id);
  });

  it("keeps the cursor in the box that was clicked after its path was typed", async () => {
    const { editor } = await showSecond();
    await part("General");
    const path = await screen.findByRole("textbox", { name: "File" });
    const name = screen.getByRole("textbox", { name: "Name" });
    await fireEvent.input(path, { target: { value: after.entry.id } });
    name.focus(); // As a click into it does.
    await fireEvent.blur(path);
    await waitFor(() => expect(editor.ai?.entry.id).toBe(after.entry.id));
    expect(document.activeElement).toBe(name);
    expect(path).toHaveProperty("value", after.entry.id);
  });

  it("gets what is clicked before the page has the path", async () => {
    const { ais, editor } = await showSecond();
    await part("General");
    const box = await screen.findByRole("textbox", { name: "File" });
    await fireEvent.input(box, { target: { value: after.entry.id } });
    await fireEvent.blur(box);
    await fireEvent.click(screen.getByRole("checkbox", { name: "Melee" }));
    await waitFor(() => expect(ais.asked("setOption")).toHaveLength(1));
    const { args } = ais.core.asked.find(({ command }) => command === "ai.setOption") ?? {};
    expect(args).toMatchObject({ id: after.entry.id });
    await waitFor(() => expect(editor.files.moving).toBeNull());
  });

  it.each(["copyAi", "exportAi", "removeAi"])(
    "has it for %s, right after it was typed",
    async (command) => {
      const { ais, editor, run } = await showSecond();
      await part("General");
      const box = await screen.findByRole("textbox", { name: "File" });
      await fireEvent.input(box, { target: { value: after.entry.id } });
      run(command);
      const message = { copyAi: "copy", exportAi: "exportScript" }[command] ?? "removeFromMap";
      const asked = () => ais.core.asked.filter((each) => each.command === `ai.${message}`);
      await waitFor(() => expect(asked()).toHaveLength(1));
      expect(asked()[0]?.args).toMatchObject({ id: after.entry.id });
      await waitFor(() => expect(editor.files.moving).toBeNull());
    },
  );

  it("is not taken from another map that is opened before it has it", async () => {
    const { ais, editor, run } = await showSecond();
    await part("General");
    const box = await screen.findByRole("textbox", { name: "File" });
    await fireEvent.input(box, { target: { value: after.entry.id } });
    settings.confirm = false;
    run("removeAi");
    ais.open("Another");
    await waitFor(() => expect(editor.files.moving).toBeNull());
    await longEnough(20);
    expect(ais.asked("removeFromMap")).toEqual([]);
  });

  it("is the first one still when the list has it further down", async () => {
    const { ais, editor } = showAi();
    await waitFor(() => expect(editor.ai?.entry.id).toBe(file.id));
    ais.views = [viewOf({ ...inMap, id: "a.wai" }), ...ais.views];
    ais.change();
    await waitFor(() => expect(editor.entries).toHaveLength(3));
    expect(editor.entry?.id).toBe(file.id);
  });
});

it("shows the AI from before once an undo takes the one that was added to the map", async () => {
  const { ais, editor } = showAi();
  const { views } = ais;
  // The map's own comes first, and is not where the user was.
  ais.views = views.toReversed();
  ais.change();
  await part("Rush rush.wai");
  const added = viewOf({ ...inMap, id: "war3mapImported\\rush.wai", problem: null });
  ais.answers.addToMap = () => {
    ais.views = [added, ...views.toReversed()];
    ais.change();
    return answered(added.entry.id);
  };
  await editor.files.addToMap();
  expect(editor.entry?.id).toBe(added.entry.id);
  ais.views = views.toReversed();
  ais.change();
  await waitFor(() => expect(editor.entries).toHaveLength(2));
  expect(editor.entry?.id).toBe(file.id);
});

it("calls a group in the list of places by its name in its own AI", async () => {
  const { ais, editor } = showAi();
  const places: Place[] = [];
  ais.shell.visit = (place) => void places.push(place);
  const other = viewOf({ ...inMap, problem: null });
  ais.change({ ...other, groups: other.groups.map((group) => ({ ...group, name: "Rushers" })) }, 1);
  await part("All Units 2");
  await part("Old In the map");
  await waitFor(() => expect(editor.ai?.entry.id).toBe(inMap.id));
  expect(places[0]?.name()).toBe("Rush · All Units");
});
