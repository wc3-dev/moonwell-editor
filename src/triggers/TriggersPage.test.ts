// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import { sendTyped } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import { itemOf } from "../scripts/testing.ts";
import { settings } from "../settings/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import {
  aMoment,
  cardOf,
  drag,
  functionOf,
  holdBack,
  items,
  onStage,
  pickFromMenu,
  rowOf,
  scriptWith,
  showStart,
  showTriggers,
  typesIn,
} from "./testing.ts";

afterEach(cleanup);

const isSelected = async (name: string) =>
  expect((await rowOf(name)).getAttribute("aria-selected")).toBe("true");
const gone = (name: string) =>
  waitFor(() => expect(screen.queryByRole("treeitem", { name })).toBeNull());
const button = (name: string) => screen.getByRole<HTMLButtonElement>("button", { name });
const nameBox = () => screen.findByRole<HTMLInputElement>("textbox", { name: "Name" });

describe("the tree", () => {
  it("has the map's own script selected at first, with its text", async () => {
    await showTriggers();
    await isSelected("Map Script");
    await screen.findByRole("heading", { name: "Map Script" });
    await scriptWith("// head");
  });

  it("asks the core once for all that is in a category", async () => {
    const { map } = await showStart();
    within(screen.getByRole("group", { name: "Kill Unit" })).getByTitle("Unit - Kill Unit");
    expect(map.asked("cards")).toEqual([{ category: 1 }]);
    await fireEvent.click(await rowOf("Note"));
    await aMoment();
    expect(map.asked("cards")).toHaveLength(1);
  });

  it("closes a category with its arrow, which selects nothing", async () => {
    await showTriggers();
    await fireEvent.click(button("Close Setup"));
    await gone("Start");
    await isSelected("Map Script");
    await fireEvent.click(button("Open Setup"));
    await rowOf("Start");
    // Nor do two quick clicks.
    await fireEvent.dblClick(button("Close Setup"));
    await isSelected("Map Script");
  });

  it("has what the filter matches, until Esc", async () => {
    await showTriggers();
    const filter = screen.getByRole("textbox", { name: "Filter triggers" });
    await fireEvent.input(filter, { target: { value: "Old" } });
    await gone("Start");
    await rowOf("Old");
    await fireEvent.keyDown(filter, { key: "Escape" });
    await rowOf("Start");
  });

  it("has the cursor in its filter once the user asks for that", async () => {
    const { command } = await showTriggers();
    command("filterContents").run();
    const filter = screen.getByRole("textbox", { name: "Filter triggers" });
    await waitFor(() => expect(document.activeElement).toBe(filter));
  });

  it("has a menu of all that can be made, by a key", async () => {
    const { command, map } = await showTriggers();
    await command("newItem").run();
    await screen.findByRole("menu");
    expect(screen.getAllByRole("menuitem").map((each) => each.textContent?.trim())).toEqual([
      ...["New Trigger", "New Custom Script", "New Comment", "New Variable", "New Category"],
    ]);
    await pickFromMenu("New Comment");
    await waitFor(() => expect(map.asked("add")).toMatchObject([{ kind: "comment" }]));
  });

  it("goes along its rows with the arrow keys, and opens and closes a category", async () => {
    await showTriggers();
    const tree = screen.getByRole("tree");
    await fireEvent.keyDown(tree, { key: "ArrowDown" });
    await isSelected("Setup");
    await fireEvent.keyDown(tree, { key: "ArrowLeft" });
    await gone("Start");
    await fireEvent.keyDown(tree, { key: "ArrowRight" });
    await rowOf("Start");
    await fireEvent.keyDown(tree, { key: "ArrowDown" });
    await isSelected("Start");
    await fireEvent.keyDown(tree, { key: "ArrowUp" });
    await isSelected("Setup");
  });

  it("goes to its first and its last row with Home and End", async () => {
    await showTriggers();
    const tree = screen.getByRole("tree");
    await rowOf("Setup");
    const rows = screen.getAllByRole("treeitem");
    await fireEvent.keyDown(tree, { key: "End" });
    expect(rows.at(-1)?.ariaSelected).toBe("true");
    await fireEvent.keyDown(tree, { key: "Home" });
    expect(rows[0]?.ariaSelected).toBe("true");
  });

  it("opens the menu by the key where the row is in sight", async () => {
    await showTriggers();
    await fireEvent.click(await rowOf("Setup"));
    const row = await rowOf("Setup");
    const done: string[] = [];
    row.scrollIntoView = () => done.push("scrolled to");
    row.getBoundingClientRect = () => {
      done.push("measured");
      return new DOMRect();
    };
    await fireEvent.contextMenu(screen.getByRole("tree"));
    await screen.findByRole("menu");
    expect(done).toEqual(["scrolled to", "measured"]);
  });

  it("goes to the category of what was selected when that is gone, else to the map's script", async () => {
    const { map } = await showStart();
    map.change({ items: items.filter(({ id }) => id !== 2) });
    await waitFor(() => isSelected("Setup"));
    await onStage("Setup");
    map.change({ items: items.filter(({ id, parent }) => id !== 1 && parent !== 1) });
    await waitFor(() => isSelected("Map Script"));
    await screen.findByRole("heading", { name: "Map Script" });
  });

  it("goes to the category around one that is gone", async () => {
    const { map } = await showStart();
    map.change({ items: [...items, itemOf(8, 1, "category", "Inner")] });
    await fireEvent.click(await rowOf("Inner"));
    await isSelected("Inner");
    map.change({ items });
    await gone("Inner");
    await isSelected("Setup");
  });

  it("goes to the category that what was selected was in at last", async () => {
    const { map } = await showStart();
    const moved = items.map((each) => (each.id === 2 ? { ...each, parent: 6 } : each));
    map.change({ items: moved });
    await waitFor(() => expect(map.asked("cards").at(-1)).toEqual({ category: 6 }));
    map.change({ items: moved.filter(({ id }) => id !== 2) });
    await gone("Start");
    await isSelected("Other");
  });

  it("leaves the keys of back and forward to the window", async () => {
    await showTriggers();
    await fireEvent.click(await rowOf("Setup"));
    const tree = screen.getByRole("tree");
    // True when nothing took the key.
    expect(await fireEvent.keyDown(tree, { key: "ArrowLeft", altKey: true })).toBe(true);
    await rowOf("Start");
  });

  it("has a category open with a filter, which its arrow and the keys leave alone", async () => {
    await showTriggers();
    await fireEvent.click(button("Close Other"));
    const filter = screen.getByRole("textbox", { name: "Filter triggers" });
    await fireEvent.input(filter, { target: { value: "Old" } });
    await rowOf("Old");
    expect((await rowOf("Other")).getAttribute("aria-expanded")).toBe("true");
    await fireEvent.click(button("Close Other"));
    await fireEvent.keyDown(filter, { key: "Escape" });
    await rowOf("Start");
    expect((await rowOf("Other")).getAttribute("aria-expanded")).toBe("false");
  });

  it("has the row in view that was picked with the filter, once that is cleared", async () => {
    await showTriggers();
    const filter = screen.getByRole("textbox", { name: "Filter triggers" });
    await fireEvent.input(filter, { target: { value: "Old" } });
    await fireEvent.click(await rowOf("Old"));
    await isSelected("Old");
    const scrolled = vi.spyOn(Element.prototype, "scrollIntoView");
    await fireEvent.keyDown(filter, { key: "Escape" });
    await rowOf("Start");
    await aMoment();
    expect(scrolled.mock.contexts).toEqual([await rowOf("Old")]);
    scrolled.mockRestore();
  });

  it("is as the user left it when the page comes back, and anew for another map", async () => {
    const { map, subject } = await showStart();
    const { editor } = subject.page.stage.props as { editor: { item: { name: string } } };
    map.open("A");
    await waitFor(() => expect(editor.item?.name).toBe("Start"));
    map.open("B");
    await waitFor(() => expect(editor.item?.name).toBe("Arena"));
  });
});

describe("making", () => {
  it("puts a new item in the category selected, and selects it", async () => {
    const { map } = await showStart();
    map.answers.add = () => {
      map.tree = { ...map.tree, items: [...items, { ...items[2], id: 9, name: "New" } as never] };
      return answered(9);
    };
    await fireEvent.click(button("New Trigger"));
    await waitFor(() => expect(map.asked("add")).toEqual([{ kind: "trigger", parent: 1 }]));
    await waitFor(() => isSelected("New"));
  });

  it("puts it at the top while the map's script is selected", async () => {
    const { map } = await showTriggers();
    await fireEvent.click(button("New Category"));
    await waitFor(() => expect(map.asked("add")).toEqual([{ kind: "category", parent: 0 }]));
  });

  it("gives a new variable the next free name", async () => {
    const { map } = await showTriggers();
    await fireEvent.click(button("New Variable"));
    const variable = {
      name: "Variable_002",
      type: "integer",
      isArray: false,
      size: 1,
      initial: "",
    };
    await waitFor(() => expect(map.asked("addVariable")).toEqual([{ parent: 0, variable }]));
  });

  it("starts a trigger anew though a deleted one had its id", async () => {
    let shown = [cardOf(2, "Start", { actions: [functionOf("0", "Loop", { id: 1 })] })];
    const { map } = await showStart({ cards: () => answered(shown) });
    const left = items.filter(({ id }) => id !== 2);
    await fireEvent.click(button("New Action"));
    await screen.findByRole("combobox");
    // It is deleted, and the core gives its id to the next one.
    shown = [];
    map.change({ items: left });
    await gone("Start");
    map.answers.add = () => {
      shown = [cardOf(2, "New")];
      map.tree = { ...map.tree, items: [...left, itemOf(2, 1, "trigger", "New")] };
      return answered(2);
    };
    await fireEvent.click(button("New Trigger"));
    await onStage("New");
    await aMoment();
    expect(screen.queryByRole("combobox")).toBeNull();
  });

  it("says why the core refused", async () => {
    const { map } = await showTriggers({ add: () => refused("badPlace", "No room.") });
    await fireEvent.click(button("New Trigger"));
    await waitFor(() => expect(map.said).toEqual([{ text: "No room.", warn: true }]));
    await isSelected("Map Script");
  });
});

describe("renaming", () => {
  async function renames(name: string): Promise<HTMLInputElement> {
    await fireEvent.contextMenu(await rowOf(name));
    await pickFromMenu(/^Rename/);
    return nameBox();
  }

  it("takes the name typed, after Enter", async () => {
    const { map } = await showTriggers();
    const box = await renames("Start");
    box.value = " Begin ";
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(map.asked("rename")).toEqual([{ id: 2, name: "Begin" }]));
    expect(document.activeElement).toBe(screen.getByRole("tree"));
  });

  it("sends nothing after Esc, nor for the same name", async () => {
    const { map } = await showTriggers();
    let box = await renames("Start");
    box.value = "Begin";
    await fireEvent.keyDown(box, { key: "Escape" });
    box = await renames("Start");
    await fireEvent.keyDown(box, { key: "Enter" });
    await aMoment();
    expect(map.asked("rename")).toEqual([]);
  });

  it("is taken back by the old name, though the core has yet to answer", async () => {
    const { map } = await showTriggers();
    const release = holdBack(map);
    for (const name of ["Begin", "Start"]) {
      const box = await renames("Start");
      box.value = name;
      await fireEvent.keyDown(box, { key: "Enter" });
    }
    await release();
    const names = [
      { id: 2, name: "Begin" },
      { id: 2, name: "Start" },
    ];
    await waitFor(() => expect(map.asked("rename")).toEqual(names));
  });

  it("starts with its key where the user is: in the row, or on the stage", async () => {
    const { command } = await showStart();
    const rename = command("rename");
    expect(rename.ready?.()).toBe(true);
    rename.run();
    const inRow = await nameBox();
    expect(inRow.closest('[role="treeitem"]')).not.toBeNull();
    await fireEvent.keyDown(inRow, { key: "Escape" });
    await fireEvent.pointerDown(await onStage("Start"));
    rename.run();
    const inHeader = await nameBox();
    expect(inHeader.closest('[role="treeitem"]')).toBeNull();
  });

  it("starts with its key in a row that did not show, whose category opens", async () => {
    const { command } = await showStart();
    await fireEvent.click(button("Close Setup"));
    await gone("Start");
    command("rename").run();
    expect((await nameBox()).value).toBe("Start");
  });

  it("brings the contents back, which can be folded away", async () => {
    const unfolded: string[] = [];
    const { map, command } = await showStart();
    map.shell.unfold = (area) => void unfolded.push(area);
    command("rename").run();
    await nameBox();
    expect(unfolded).toEqual(["contents"]);
  });

  it("starts with its key in a row that the filter left out, which is cleared", async () => {
    const { command } = await showStart();
    const filter = screen.getByRole<HTMLInputElement>("textbox", { name: "Filter triggers" });
    await fireEvent.input(filter, { target: { value: "old" } });
    await gone("Start");
    command("rename").run();
    expect((await nameBox()).value).toBe("Start");
    expect(filter.value).toBe("");
  });
});

describe("the keys that make things", () => {
  it("make a trigger, and begin a line in the one selected", async () => {
    const { map, command } = await showTriggers();
    expect(command("newEvent").ready?.()).toBe(false);
    await fireEvent.click(await rowOf("Start"));
    await onStage("Start");
    for (const [id, name] of [
      ["newEvent", "New Event"],
      ["newCondition", "New Condition"],
      ["newAction", "New Action"],
    ] as const) {
      expect(command(id).ready?.()).toBe(true);
      command(id).run();
      const box = await screen.findByRole("combobox", { name });
      await waitFor(() => expect(document.activeElement).toBe(box));
    }
    await command("newTrigger").run();
    await command("newComment").run();
    expect(map.asked("add")).toEqual([
      { kind: "trigger", parent: 1 },
      { kind: "comment", parent: 1 },
    ]);
  });

  it("switch the trigger or script selected on and off, as the stage does", async () => {
    const { map, command } = await showStart();
    await fireEvent.click(await rowOf("Start"));
    // A key that is held turns it once.
    expect(["enableTrigger", "initiallyOn"].map((id) => command(id).once)).toEqual([true, true]);
    await command("enableTrigger").run();
    await command("initiallyOn").run();
    expect(map.asked("setOptions")).toEqual([
      { id: 2, options: { enabled: false } },
      { id: 2, options: { initiallyOn: false } },
    ]);
    for (const name of ["Setup", "Variable_001"]) {
      await fireEvent.click(await rowOf(name));
      expect(command("enableTrigger").ready?.(), name).toBe(false);
    }
  });

  it("take back what was switched, by key or on the stage, though the core has yet to answer", async () => {
    const { map, command } = await showStart();
    const release = holdBack(map);
    const running = [command("enableTrigger").run(), command("enableTrigger").run()];
    await fireEvent.click(screen.getByRole("checkbox", { name: "Enabled" }));
    running.push(command("initiallyOn").run(), command("initiallyOn").run());
    await release();
    await Promise.all(running);
    const options = [
      { enabled: false },
      { enabled: true },
      { enabled: false },
      { initiallyOn: false },
      { initiallyOn: true },
    ];
    expect(map.asked("setOptions")).toEqual(options.map((options) => ({ id: 2, options })));
  });

  it("do nothing for what has no events, nor when the triggers cannot be edited", async () => {
    const { command } = await showTriggers();
    for (const name of ["Spell", "Note", "Setup"]) {
      await fireEvent.click(await rowOf(name));
      expect(command("newAction").ready?.(), name).toBe(false);
    }
    cleanup();
    const locked = await showStart({}, { problem: "They cannot be read." });
    expect(locked.command("newAction").ready?.()).toBe(false);
    expect(locked.command("newTrigger").ready?.()).toBe(false);
    expect(locked.command("enableTrigger").ready?.()).toBe(false);
  });
});

describe("deleting", () => {
  it("asks first", async () => {
    const { map, command } = await showStart();
    command("deleteObject").run();
    const dialog = within(await screen.findByRole("dialog"));
    dialog.getByText("Delete Start?");
    await fireEvent.click(dialog.getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    command("deleteObject").run();
    const again = within(await screen.findByRole("dialog"));
    await fireEvent.click(again.getByRole("button", { name: "Delete" }));
    await waitFor(() => expect(map.asked("delete")).toEqual([{ id: 2 }]));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("names the triggers that would have a value missing", async () => {
    const { map, command } = await showStart({ emptiedByDelete: () => answered(["Old"]) });
    command("deleteObject").run();
    const dialog = within(await screen.findByRole("dialog"));
    dialog.getByText("Delete Start?");
    dialog.getByText("1 trigger uses it, and would have a value missing:");
    expect(dialog.getByRole("listitem").textContent).toBe("Old");
    expect(map.asked("emptiedByDelete")).toEqual([{ id: 2 }]);
    expect(map.asked("delete")).toEqual([]);
  });

  it("is not asked about when the settings have it ask nothing", async () => {
    const { map, command } = await showStart();
    settings.confirm = false;
    try {
      command("deleteObject").run();
      await waitFor(() => expect(map.asked("delete")).toEqual([{ id: 2 }]));
      expect(screen.queryByRole("dialog")).toBeNull();
    } finally {
      settings.confirm = true;
    }
  });

  it("says that all of a category goes", async () => {
    await showTriggers();
    await fireEvent.contextMenu(await rowOf("Other"));
    await pickFromMenu(/^Delete/);
    await screen.findByText("Delete Other and everything in it?");
  });

  it("has nothing to do with the map's own script", async () => {
    const { command } = await showTriggers();
    const { ready } = command("deleteObject");
    expect(ready?.()).toBe(false);
    await fireEvent.click(await rowOf("Setup"));
    expect(ready?.()).toBe(true);
  });
});

it("a new script is closed in the script editor, though a deleted one with its id was open there", async () => {
  const { map, scripts } = await showStart();
  scripts.open(3);
  expect(scripts.scripts.map(({ id }) => id)).toEqual([0, 3]);
  const left = items.filter(({ id }) => id !== 3);
  map.change({ items: left });
  await gone("Spell");
  map.answers.add = () => {
    map.tree = { ...map.tree, items: [...left, itemOf(3, 1, "script", "New")] };
    return answered(3);
  };
  await fireEvent.click(button("New Custom Script"));
  await rowOf("New");
  await aMoment();
  expect(scripts.scripts.map(({ id }) => id)).toEqual([0]);
});

describe("the menu of a row", () => {
  const entry = (name: string | RegExp) => screen.queryByRole("menuitem", { name });

  it("makes things, and only opens the map's own script besides", async () => {
    const { map, scripts } = await showTriggers();
    await fireEvent.contextMenu(await rowOf("Map Script"));
    await screen.findByRole("menuitem", { name: "New Trigger" });
    expect([entry(/^Rename/), entry(/^Delete/)]).toEqual([null, null]);
    await pickFromMenu("Open in Script Editor");
    expect([map.shown, scripts.shown?.id]).toEqual([["showScripts"], 0]);
  });

  it("opens a script, as a double click on it does, and nothing else", async () => {
    const { map, scripts } = await showTriggers();
    await fireEvent.dblClick(await rowOf("Start"));
    expect(map.shown).toEqual([]);
    await fireEvent.dblClick(await rowOf("Spell"));
    expect(scripts.shown?.id).toBe(3);
    await fireEvent.contextMenu(await rowOf("Start"));
    await screen.findByRole("menuitem", { name: "New Trigger" });
    expect(entry("Open in Script Editor")).toBeNull();
  });

  it("shows the keys, and opens with the keyboard's own at the row selected", async () => {
    await showTriggers();
    await fireEvent.click(await rowOf("Start"));
    await fireEvent.contextMenu(screen.getByRole("tree"), { button: 0 });
    await screen.findByRole("menuitem", { name: "Rename F2" });
    screen.getByRole("menuitem", { name: "Delete Delete" });
  });
});

describe("triggers that cannot be edited", () => {
  const problem = "They have functions the game does not know.";

  it("say why, and nothing can be made, renamed, moved or deleted", async () => {
    const { command } = await showStart({}, { problem });
    screen.getByText(problem);
    for (const name of ["New Trigger", "New Variable"]) expect(button(name).disabled).toBe(true);
    const switches = screen.getByRole("checkbox", { name: "Initially on" }).closest("fieldset");
    expect(switches?.disabled).toBe(true);
    expect(command("deleteObject").ready?.()).toBe(false);
    expect((await rowOf("Start")).getAttribute("draggable")).toBe("false");
    await fireEvent.contextMenu(await rowOf("Start"));
    const rename = await screen.findByRole("menuitem", { name: /^Rename/ });
    expect(rename.hasAttribute("data-disabled")).toBe(true);
  });

  it("show their scripts, which can be selected and not typed in", async () => {
    await showTriggers({}, { problem });
    expect((await scriptWith("// head")).readOnly).toBe(true);
    expect(screen.getByRole<HTMLTextAreaElement>("textbox", { name: "Comment" }).disabled).toBe(
      true,
    );
  });
});

describe("dragging a row", () => {
  async function drags(name: string, onto: string, y: number) {
    const [from, to] = [await rowOf(name), await rowOf(onto)];
    await drag(from, "dragstart");
    await drag(to, "dragover", y);
    await drag(to, "drop", y);
  }

  it("into a category moves it to the end there", async () => {
    const { map } = await showTriggers();
    await drags("Start", "Other", 20);
    await waitFor(() => expect(map.asked("move")).toEqual([{ id: 2, parent: 6, index: 1 }]));
  });

  it("before another moves it there", async () => {
    const { map } = await showTriggers();
    await drags("Note", "Start", 2);
    await waitFor(() => expect(map.asked("move")).toEqual([{ id: 4, parent: 1, index: 0 }]));
  });

  it("to the edge of a category at the top lights that, which it goes into", async () => {
    await showTriggers();
    const other = await rowOf("Other");
    await drag(await rowOf("Start"), "dragstart");
    await drag(other, "dragover", 2);
    expect(other.className).toContain("outline-accent");
    expect(other.className).not.toContain("shadow");
  });

  it("into a closed category opens it", async () => {
    await showTriggers();
    await fireEvent.click(button("Close Other"));
    await gone("Old");
    await drags("Start", "Other", 20);
    await rowOf("Old");
  });

  it("that rests on a closed category opens it", async () => {
    await showTriggers();
    await fireEvent.click(button("Close Other"));
    await gone("Old");
    await drag(await rowOf("Start"), "dragstart");
    await drag(await rowOf("Other"), "dragover", 20);
    await waitFor(() => rowOf("Old"), { timeout: 2000 });
  });

  it("is not for the map's own script", async () => {
    await showTriggers();
    expect((await rowOf("Map Script")).getAttribute("draggable")).toBe("false");
  });
});

describe("the map's own script", () => {
  async function typesComment(text: string) {
    const comment = await screen.findByRole("textbox", { name: "Comment" });
    await fireEvent.input(comment, { target: { value: text } });
    return comment;
  }

  it("sends its comment when the box is left, and its code by itself", async () => {
    const { map } = await showTriggers();
    await fireEvent.blur(await typesComment("New top"));
    await waitFor(() => expect(map.asked("setHeader")).toEqual([{ comment: "New top" }]));
    const script = await scriptWith("// head");
    await typesIn(script, "// new\n// head");
    await fireEvent.blur(script);
    await waitFor(() => expect(map.asked("setHeader")[1]).toEqual({ code: "// new\n// head" }));
  });

  it("sends what is typed when a save asks", async () => {
    const { map } = await showTriggers();
    await typesComment("New top");
    sendTyped();
    await waitFor(() => expect(map.asked("setHeader")).toEqual([{ comment: "New top" }]));
  });

  it("sends a comment that is again as it was, once a save had another one go", async () => {
    const { map } = await showTriggers();
    const comment = await typesComment("New top");
    sendTyped();
    await typesComment("Top");
    await fireEvent.blur(comment);
    await waitFor(() =>
      expect(map.asked("setHeader")).toEqual([{ comment: "New top" }, { comment: "Top" }]),
    );
  });

  it("shows what an undo made of it, which is no edit", async () => {
    const { map } = await showTriggers();
    await scriptWith("// head");
    map.change({ headerCode: "// undone", headerComment: "Older" });
    await scriptWith("// undone");
    expect(screen.getByRole<HTMLTextAreaElement>("textbox", { name: "Comment" }).value).toBe(
      "Older",
    );
    sendTyped();
    expect(map.asked("setHeader")).toEqual([]);
  });

  it("opens in the Script Editor", async () => {
    const { scripts } = await showTriggers();
    await fireEvent.click(await screen.findByRole("button", { name: "Open in Script Editor" }));
    expect(scripts.shown?.id).toBe(0);
  });
});

describe("the page", () => {
  it("says why the triggers cannot be shown", async () => {
    await showTriggers({ catalog: () => refused("noCatalog", "Point to Warcraft III first.") });
    await screen.findByText("Point to Warcraft III first.");
  });

  it("has no menu open when it comes back", async () => {
    const { subject } = await showStart();
    await fireEvent.contextMenu(await onStage("Start"));
    await screen.findByRole("menu");
    cleanup();
    showPage(subject.page);
    await onStage("Start");
    await aMoment();
    expect(screen.queryByRole("menu")).toBeNull();
  });

  it("goes to a trigger whose category is in itself, as a damaged file may have it", async () => {
    const { map, subject } = await showTriggers();
    const { editor } = subject.page.stage.props as { editor: TriggerEditor };
    const loop = [itemOf(8, 8, "category", "Loop"), itemOf(9, 8, "trigger", "Lost")];
    map.change({ items: [...items, ...loop] });
    const itemNow = editor.itemOf.bind(editor);
    let asked = 0;
    // Without this the test would never end.
    editor.itemOf = (id) => {
      if (++asked > 100_000) throw new Error("It never ends.");
      return itemNow(id);
    };
    await editor.go(9);
    expect(editor.item?.name).toBe("Lost");
  });

  it("says that they are changed while they are", async () => {
    const { subject } = await showTriggers();
    const state = (changes: number) => ({
      dirty: changes > 0,
      canUndo: false,
      canRedo: false,
      parts: { triggers: { version: 1, changes } },
    });
    const texts = [0, 1, 3].map((changes) => subject.changed?.(state(changes)));
    expect(texts).toEqual(["", "Triggers", "Triggers"]);
  });

  it("opens a trigger for another page, also before the tree was read", async () => {
    const { map, subject } = await showTriggers({
      uses: () => answered({ users: [{ id: 2, name: "Start", inText: false }], emptied: [] }),
    });
    const uses = await subject.usedBy?.find(["gg_snd_Horn"]);
    expect(map.asked("uses")).toEqual([{ names: ["gg_snd_Horn"] }]);
    map.change();
    subject.usedBy?.show(uses?.users[0]?.id ?? -1);
    await vi.waitFor(() => isSelected("Start"));
    await screen.findByRole("heading", { name: "Start" });
  });

  it("shows no more once it is gone, and sends what was typed on it", async () => {
    const { map } = await showTriggers();
    const comment = await screen.findByRole("textbox", { name: "Comment" });
    await fireEvent.input(comment, { target: { value: "Last" } });
    cleanup();
    await vi.waitFor(() => expect(map.asked("setHeader")).toEqual([{ comment: "Last" }]));
  });
});
