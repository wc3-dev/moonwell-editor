// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { MapTables } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { type Desk, openTerrain } from "./desk.svelte.testing.ts";

let desk: Desk;
afterEach(() => desk.stop());

const claws = (percent: number) => ({ id: "ratf", percent });
const nothing = { id: "", percent: 0 };
const has = (percent: number): MapTables => ({
  items: [{ number: 0, name: "Boss", sets: [{ items: [claws(percent)] }] }],
  groups: [],
});
let kept: MapTables;
let refuses: boolean;

/** The tables over a core that keeps what it is sent. In the one chosen a line waits for its type. */
async function open() {
  kept = has(100);
  refuses = false;
  desk = await openTerrain({
    answers: {
      "terrain.tables": () => answered(kept),
      "terrain.setTables": (given: MapTables) => {
        if (refuses) return refused("terrainFile", "The map cannot be written.");
        kept = given;
        void desk.changed({});
        return answered();
      },
    },
  });
  const { chosen, tables } = desk.editor;
  chosen.table = { kind: "itemTable", number: 0 };
  await vi.waitFor(() => expect(tables.itemTable).not.toBeNull());
  tables.wait([{ items: [claws(100), nothing] }]);
  flushSync();
  return tables;
}
const itemsOf = ({ itemTable }: Desk["editor"]["tables"]) => itemTable?.sets[0]?.items;

/** What an undo or a redo does. */
async function goTo(tables: MapTables): Promise<void> {
  kept = tables;
  await desk.changed({});
  await vi.waitFor(() => expect(desk.editor.tables.now).toEqual(tables));
  flushSync();
}

describe("a line that waits for its type", () => {
  it("waits on when another is changed, and gives way to what an undo brings back", async () => {
    const tables = await open();
    await tables.setTable({ sets: [{ items: [claws(60), nothing] }] });
    expect(kept).toEqual(has(60));
    expect(itemsOf(tables)).toEqual([claws(60), nothing]);
    await goTo(has(100));
    expect(itemsOf(tables)).toEqual([claws(100)]);
    // A redo does not bring it back either.
    await goTo(has(60));
    expect(itemsOf(tables)).toEqual([claws(60)]);
  });

  it("is not in a new table that has the number of the one that was deleted", async () => {
    const tables = await open();
    tables.remove();
    await vi.waitFor(() => expect(tables.now?.items).toEqual([]));
    await desk.editor.addTable("itemTable");
    await vi.waitFor(() => expect(tables.itemTable?.name).toBe("Item Table 1"));
    expect(kept.items[0]?.sets).toEqual([]);
    expect(tables.itemTable?.sets).toEqual([]);
  });

  it("shows beside what the map has once a change of that is refused", async () => {
    const tables = await open();
    refuses = true;
    expect(await tables.setTable({ sets: [{ items: [claws(60), nothing] }] })).toBe(false);
    flushSync();
    expect(tables.refused).toBe("The map cannot be written.");
    expect(itemsOf(tables)).toEqual([claws(100), nothing]);
  });
});

describe("changes that come before the core has answered the last", () => {
  const boss = { number: 0, name: "Boss", sets: [{ items: [claws(100)] }] };
  const named = () => kept.items.map(({ name }) => name);
  /** Ends once the core has all and its answers show. */
  const settled = () => new Promise((resolve) => setTimeout(resolve, 20));

  it("keep a table that was deleted away", async () => {
    const tables = await open();
    const three = [0, 1, 2].map((number) => ({ ...boss, number, name: `Boss ${number}` }));
    await goTo({ items: three, groups: [] });
    for (const number of [0, 1]) {
      desk.editor.chosen.table = { kind: "itemTable", number };
      flushSync();
      tables.remove();
    }
    void desk.editor.addTable("randomGroup");
    await settled();
    expect([named(), kept.groups.length]).toEqual([["Boss 2"], 1]);
  });

  it("make two of two, and leave a new one there", async () => {
    const tables = await open();
    await Promise.all([desk.editor.addTable("itemTable"), desk.editor.addTable("itemTable")]);
    expect(named()).toEqual(["Boss", "Item Table 2", "Item Table 3"]);
    desk.editor.chosen.table = { kind: "itemTable", number: 0 };
    flushSync();
    const added = desk.editor.addTable("itemTable");
    await Promise.all([added, tables.setTable({ name: "Big boss" })]);
    expect(named()).toEqual(["Big boss", "Item Table 2", "Item Table 3", "Item Table 4"]);
    flushSync();
    expect(tables.itemTable?.name).toBe("Item Table 4");
  });

  it("say in the status bar why one is not made or deleted, which leaves all as it was", async () => {
    const tables = await open();
    refuses = true;
    tables.remove();
    flushSync();
    expect(tables.itemTable).toBeNull();
    await settled();
    flushSync();
    expect([named(), tables.itemTable?.name, tables.refused]).toEqual([["Boss"], "Boss", ""]);
    // With the line that waited for its type.
    expect(itemsOf(tables)).toEqual([claws(100), nothing]);
    expect(await tables.add("itemTable")).toBeNull();
    const why = "The map cannot be written.";
    expect(desk.said).toEqual([why, why]);
  });
});
