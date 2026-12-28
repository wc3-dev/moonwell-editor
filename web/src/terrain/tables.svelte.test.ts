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
