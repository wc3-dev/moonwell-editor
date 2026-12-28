// @vitest-environment jsdom
import { cleanup, fireEvent, screen } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { cameraMark, footman, regionMark } from "../../mapView/testing.ts";
import { areas, type Desk, openTerrain, showAreas } from "../desk.svelte.testing.ts";
import { groupsOf } from "./groups.ts";

const knight = { typeId: "hkni", name: "Knight" };
const things = [
  footman({ number: 3, x: 300 }),
  footman({ number: 1 }),
  footman({ number: 2, ref: "gg_unit_hkni_0002", ...knight }),
  footman({ number: 4, kind: "item", typeId: "ratf", name: "Claws" }),
];

let desk: Desk;
afterEach(() => {
  cleanup();
  desk?.stop();
  vi.unstubAllGlobals();
});

async function open(regions = [regionMark()]) {
  desk = await openTerrain({ things, regions, cameras: [cameraMark()] });
  showAreas(desk);
  flushSync();
  return desk.editor;
}

const { contents } = areas;
const rows = () =>
  contents()
    .getAllByRole("treeitem")
    .map((row) =>
      [...row.querySelectorAll("span")].map((each) => each.textContent).filter(Boolean),
    );
const row = (name: RegExp) => contents().getByRole("treeitem", { name });
const chosen = () =>
  contents()
    .getAllByRole("treeitem", { selected: true })
    .map((each) => each.textContent?.trim());

it("the groups are the types of each kind by name, with their things by number", () => {
  const groups = groupsOf(things);
  expect([...groups.keys()]).toEqual(["unit", "item"]);
  expect(groups.get("unit")?.map(({ name, numbers }) => [name, numbers])).toEqual([
    ["Footman", [1, 3]],
    ["Knight", [2]],
  ]);
});

describe("the contents", () => {
  it("have each type with its count, the regions and the cameras", async () => {
    await open();
    expect(rows()).toEqual([
      ["Units", "3"],
      ["Footman", "2"],
      ["Knight", "1"],
      ["Items", "1"],
      ["Claws", "1"],
      ["Regions", "1"],
      ["Spawn"],
      ["Cameras", "1"],
      ["Intro"],
      // They are there to make the first with.
      ["Item tables", "0"],
      ["Random groups", "0"],
    ]);
  });

  it("open and close a type with a click, which leaves what is chosen as it is", async () => {
    const editor = await open();
    editor.chosen.choose([2]);
    const looks = vi.spyOn(editor.view, "frame");
    await fireEvent.click(row(/^Footman/));
    expect([rows().length, editor.chosen.numbers]).toEqual([13, [2]]);
    await fireEvent.click(row(/^Footman/));
    expect([rows().length, editor.chosen.numbers]).toEqual([11, [2]]);
    await fireEvent.dblClick(row(/^Footman/));
    expect(looks).not.toHaveBeenCalled();
  });

  it("choose all of a type from its menu, and only then have the menu of what is chosen", async () => {
    const editor = await open();
    await fireEvent.contextMenu(row(/^Footman/));
    expect(editor.chosen.numbers).toEqual([]);
    const names = () => screen.getAllByRole("menuitem").map((item) => item.textContent?.trim());
    await screen.findByRole("menu");
    expect(names()).toEqual(["Select all", "Place more of these", "Show in the Object Editor"]);
    await fireEvent.click(screen.getByRole("menuitem", { name: "Select all" }));
    expect(editor.chosen.numbers).toEqual([1, 3]);
    expect(chosen()).toEqual([expect.stringMatching(/^Footman/)]);
    await fireEvent.contextMenu(row(/^Footman/));
    await screen.findByRole("menuitem", { name: /^Cut/ });
    expect(editor.chosen.numbers).toEqual([1, 3]);
  });

  it("choose all of a type with Ctrl and the arrow keys, and one thing once it is open", async () => {
    const editor = await open();
    await fireEvent.click(row(/^Footman/), { ctrlKey: true });
    expect(editor.chosen.numbers).toEqual([1, 3]);
    await fireEvent.click(row(/^Knight/), { ctrlKey: true });
    expect(editor.chosen.numbers).toEqual([1, 3, 2]);
    await fireEvent.keyDown(contents().getByRole("tree"), { key: "ArrowUp" });
    expect(editor.chosen.numbers).toEqual([1, 3]);
    await fireEvent.keyDown(contents().getByRole("tree"), { key: "ArrowRight" });
    await fireEvent.keyDown(contents().getByRole("tree"), { key: "ArrowDown" });
    expect(editor.chosen.numbers).toEqual([1]);
    await fireEvent.keyDown(contents().getByRole("tree"), { key: "ArrowDown" });
    expect(editor.chosen.numbers).toEqual([3]);
  });

  it("go to the first and the last that can be chosen with Home and End", async () => {
    const editor = await open();
    const tree = contents().getByRole("tree");
    await fireEvent.keyDown(tree, { key: "End" });
    expect([editor.chosen.camera?.name, editor.chosen.numbers]).toEqual(["Intro", []]);
    await fireEvent.keyDown(tree, { key: "Home" });
    expect([editor.chosen.camera, editor.chosen.numbers]).toEqual([null, [1, 3]]);
  });

  it("leave the keys of back and forward to the window", async () => {
    await open();
    await fireEvent.click(row(/^Footman/), { ctrlKey: true });
    const tree = contents().getByRole("tree");
    // True when nothing took the key.
    expect(await fireEvent.keyDown(tree, { key: "ArrowRight", altKey: true })).toBe(true);
    expect(rows()).toHaveLength(11);
    expect(await fireEvent.keyDown(tree, { key: "ArrowRight" })).toBe(false);
  });

  it("choose several regions with Ctrl, and those up to one with Shift, things too", async () => {
    const editor = await open(
      ["Gate", "Spawn", "Tower"].map((name, at) => regionMark({ number: at + 1, name })),
    );
    const numbers = () => editor.chosen.regions.map(({ number }) => number);
    await fireEvent.click(row(/^Gate/));
    await fireEvent.click(row(/^Tower/), { ctrlKey: true });
    expect([numbers(), chosen()]).toEqual([
      [1, 3],
      ["Gate", "Tower"],
    ]);
    await fireEvent.click(row(/^Tower/), { ctrlKey: true });
    expect(numbers()).toEqual([1]);
    await fireEvent.click(row(/^Gate/));
    await fireEvent.click(row(/^Tower/), { shiftKey: true });
    expect([numbers(), editor.tools.group]).toEqual([[1, 2, 3], "select"]);
    // A camera goes with nothing else.
    await fireEvent.click(row(/^Intro/), { ctrlKey: true });
    expect([numbers(), editor.chosen.camera?.name]).toEqual([[], "Intro"]);

    await fireEvent.click(row(/^Footman/));
    await fireEvent.keyDown(contents().getByRole("tree"), { key: "ArrowDown" });
    expect(editor.chosen.numbers).toEqual([1]);
    const second = contents()
      .getAllByRole("treeitem")
      .findLast((each) => each.getAttribute("aria-level") === "3");
    if (second) await fireEvent.click(second, { shiftKey: true });
    expect(editor.chosen.numbers).toEqual([1, 3]);
  });

  it("have the cursor in their filter once the user asks for that, with what is there to type over", async () => {
    const editor = await open();
    editor.contents.filter = "foot";
    editor.filterContents();
    flushSync();
    const filter = contents().getByRole<HTMLInputElement>("textbox");
    expect(document.activeElement).toBe(filter);
    expect([filter.selectionStart, filter.selectionEnd]).toEqual([0, 4]);
  });

  it("take the tools of a region from those that do not choose, and the view there with a double click", async () => {
    const editor = await open();
    editor.use("ground");
    const looks = vi.spyOn(editor.view, "frame");
    await fireEvent.click(row(/^Spawn/));
    await fireEvent.dblClick(row(/^Spawn/));
    expect([editor.tools.group, editor.chosen.region?.name]).toEqual(["regions", "Spawn"]);
    expect(looks).toHaveBeenCalledTimes(1);
  });

  it("close a kind with a click, and have only what is sought for", async () => {
    await open();
    await fireEvent.click(row(/^Units/));
    expect(rows().slice(0, 2)).toEqual([
      ["Units", "3"],
      ["Items", "1"],
    ]);
    const box = contents().getByRole("textbox", { name: "Filter Objects…" });
    await fireEvent.input(box, { target: { value: "hkni" } });
    expect(rows()).toEqual([
      ["Units", "1"],
      ["Knight", "1"],
    ]);
    await fireEvent.input(box, { target: { value: "zz" } });
    contents().getByText(/zz/);
    await fireEvent.keyDown(box, { key: "Escape" });
    expect(rows()).toHaveLength(9);
  });

  it("are made anew when things come, go or turn into another type, and not when they move", async () => {
    const editor = await open();
    const before = editor.contents.groups;
    await desk.changed({ things: [footman({ number: 1, x: 640 })] });
    expect(editor.contents.groups).toBe(before);
    await desk.changed({ things: [footman({ number: 1, ...knight })] });
    flushSync();
    expect(rows().slice(1, 3)).toEqual([
      ["Footman", "1"],
      ["Knight", "2"],
    ]);
    await desk.changed({ gone: [3] });
    flushSync();
    expect(rows()[1]).toEqual(["Knight", "2"]);
  });

  const six = [1, 2, 3, 4, 5, 6].map((number) => footman({ number, x: number * 10 }));

  it("stay where they are when a heading is folded, and go to what is chosen on the map", async () => {
    desk = await openTerrain({ things: [...six, footman({ number: 7, ...knight })] });
    showAreas(desk);
    flushSync();
    const tree = contents().getByRole("tree");
    // Three lines show.
    Object.defineProperty(tree, "clientHeight", { value: 66 });
    const choose = (number: number) => {
      desk.editor.chosen.choose([number]);
      flushSync();
    };
    choose(1);
    tree.scrollTop = 110;
    await fireEvent.click(row(/^Regions/));
    flushSync();
    expect(tree.scrollTop).toBe(110);
    // An edit of what is chosen changes nothing of that.
    await desk.changed({ things: [footman({ number: 1, x: 640 })] });
    expect(tree.scrollTop).toBe(110);
    choose(7);
    expect(tree.scrollTop).toBeLessThan(110);
  });

  it("go on with Shift from the line that was clicked last", async () => {
    desk = await openTerrain({ things: six });
    showAreas(desk);
    const { chosen, contents: list } = desk.editor;
    const type = list.lines.find(({ key }) => key === "unit hfoo");
    if (type) list.toggle(type);
    flushSync();
    // Under "Units" and "Footman".
    const line = (at: number) => contents().getAllByRole("treeitem")[at + 1] as Element;
    await fireEvent.click(line(1));
    await fireEvent.click(line(4), { ctrlKey: true });
    await fireEvent.click(line(4), { ctrlKey: true });
    await fireEvent.click(line(6), { shiftKey: true });
    expect(chosen.numbers).toEqual([4, 5, 6]);
  });

  it("have every heading open while they are filtered, and as it was after that", async () => {
    const { contents: list } = await open();
    const isOpen = () => row(/^Units/).getAttribute("aria-expanded");
    list.filter = "foot";
    flushSync();
    await fireEvent.click(row(/^Units/));
    flushSync();
    expect(isOpen()).toBe("true");
    list.filter = "";
    flushSync();
    expect(isOpen()).toBe("true");
  });

  it("have the menu of the things on the map", async () => {
    const editor = await open();
    await fireEvent.click(row(/^Knight/), { ctrlKey: true });
    await fireEvent.contextMenu(row(/^Knight/));
    expect(editor.chosen.numbers).toEqual([2]);
    await fireEvent.click(await screen.findByRole("menuitem", { name: /^Place more/ }));
    expect(editor.tools.placing.typeId).toBe("hkni");
  });
});
