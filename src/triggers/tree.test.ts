import { describe, expect, it } from "vitest";
import type { TreeItem, TriggerItemKind } from "../bridge/index.ts";
import { itemOf } from "../scripts/testing.ts";
import { actedOn, dropPlaceAt, treeDrop, treeRows } from "./tree.ts";

describe("what a rename or a delete acts on", () => {
  const root = itemOf(0, null, "root", "Map");
  const category = itemOf(1, 0, "category", "Setup");
  const trigger = itemOf(2, 1, "trigger", "Start");

  it("is what is selected in the tree, a category too", () => {
    expect(actedOn(trigger, "tree", 1)).toBe(trigger);
    expect(actedOn(category, "tree", 1)).toBe(category);
  });

  it("is a card on the grid, and not the category that shows when no card is selected", () => {
    expect(actedOn(trigger, "grid", 1)).toBe(trigger);
    expect(actedOn(category, "grid", 1)).toBeNull();
    const inner = itemOf(3, 1, "category", "Inner");
    expect(actedOn(inner, "grid", 1)).toBe(inner);
  });

  it("is never the map, or nothing", () => {
    expect(actedOn(root, "tree", null)).toBeNull();
    expect(actedOn(null, "tree", null)).toBeNull();
  });
});

describe("the rows of the tree", () => {
  const items = [
    itemOf(0, null, "root", "Map"),
    itemOf(1, 0, "category", "Setup"),
    itemOf(2, 1, "trigger", "Start"),
    itemOf(3, 0, "category", "Later", { expanded: false }),
    itemOf(4, 3, "variable", "Score"),
  ];

  it("are what is in each open category, one deeper", () => {
    const rows = treeRows(items, (item) => item.expanded, "");
    expect(rows.map(({ item, depth, children }) => [item.id, depth, children])).toEqual([
      [0, 0, true],
      [1, 1, true],
      [2, 2, false],
      [3, 1, true],
    ]);
  });

  it("with a filter have what is in a closed category, with the categories around it", () => {
    const rows = treeRows(items, () => false, " scor");
    expect(rows.map((row) => row.item.id)).toEqual([0, 3, 4]);
  });
});

describe("dropping an item", () => {
  const item = (id: number, parent: number | null, kind: TriggerItemKind) =>
    itemOf(id, parent, kind, String(id));
  const items = [
    item(0, null, "root"),
    item(1, 0, "category"),
    item(2, 1, "trigger"),
    item(3, 1, "trigger"),
    item(4, 1, "category"),
    item(5, 4, "trigger"),
    item(6, 0, "category"),
    item(7, 6, "variable"),
  ];
  const at = (id: number) => items.find((each) => each.id === id) as TreeItem;
  const drop = (id: number, place: Parameters<typeof treeDrop>[3], target: number, open = false) =>
    treeDrop(items, at(id), at(target), place, () => open);

  it("before or after another puts it there, counted with it taken out", () => {
    expect(drop(2, "after", 3)).toMatchObject({ parent: 1, index: 1 });
    expect(drop(3, "before", 2)).toMatchObject({ parent: 1, index: 0 });
  });

  it("into a category puts it at the end there", () => {
    expect(drop(2, "inside", 6)).toMatchObject({ parent: 6, index: 1 });
  });

  it("below an open category puts it first there", () => {
    expect(drop(7, "after", 4, true)).toMatchObject({ parent: 4, index: 0 });
    expect(drop(7, "after", 4)).toMatchObject({ parent: 1, index: 3 });
  });

  it("does nothing on itself or inside itself, nor for the map", () => {
    expect(drop(1, "inside", 1)).toBeNull();
    expect(drop(1, "before", 5)).toBeNull();
    expect(drop(0, "before", 5)).toBeNull();
  });

  it("puts nothing but categories right under the map", () => {
    expect(drop(2, "inside", 0)).toBeNull();
    expect(drop(2, "before", 6)).toMatchObject({ parent: 6, index: 1 });
    expect(drop(4, "before", 6)).toMatchObject({ parent: 0, index: 1 });
    expect(drop(4, "inside", 0)).toMatchObject({ parent: 0, index: 2 });
  });

  it("right below the map puts a category first", () => {
    expect(drop(6, "after", 0, true)).toEqual({ parent: 0, index: 0, shows: "after" });
  });

  it("shows a line where it goes, or the category that it goes to the end of", () => {
    const shown = (...args: Parameters<typeof drop>) => drop(...args)?.shows;
    expect([shown(2, "after", 3), shown(2, "before", 3)]).toEqual(["after", "before"]);
    // Right under the map, the end of a category is meant on either side of the line.
    expect([shown(2, "before", 6), shown(2, "after", 6)]).toEqual(["inside", "inside"]);
    expect(shown(2, "after", 6, true)).toBe("after");
    // Nothing goes above the map.
    expect(shown(4, "before", 0)).toBe("inside");
  });
});

describe("the place on a row", () => {
  it("has a middle on a category and none on anything else", () => {
    expect([2, 13, 24].map((y) => dropPlaceAt(y, 26, true))).toEqual(["before", "inside", "after"]);
    expect([12, 14].map((y) => dropPlaceAt(y, 26, false))).toEqual(["before", "after"]);
  });
});
