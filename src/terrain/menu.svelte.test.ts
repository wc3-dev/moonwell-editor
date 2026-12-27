// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { MenuItem } from "../controls/index.ts";
import { entryOf } from "../lists/testing.ts";
import { footman } from "../mapView/testing.ts";
import { type Desk, openTerrain } from "./desk.svelte.testing.ts";
import { menuOf } from "./menu.ts";

let desk: Desk;
afterEach(() => {
  desk.stop();
  vi.unstubAllGlobals();
});

/** The menu of a right click with a thing under the mouse, or none for 0. */
async function click(number: number) {
  await desk.hover(number);
  return menuOf(desk.editor, desk.shell, desk.lists);
}
const named = (items: MenuItem[] | null, off = false) =>
  items?.flatMap((item) => (item !== "line" && (!off || item.off) ? [item.name] : []));
const run = (items: MenuItem[] | null, name: string) => {
  const item = items?.find((item) => item !== "line" && item.name === name);
  if (item && item !== "line") item.run();
};

describe("the menu of a right click on the map", () => {
  it("is of the thing under the mouse, which it chooses, and keeps the others chosen with it", async () => {
    desk = await openTerrain({ things: [footman(), footman({ number: 2 })] });
    const { chosen } = desk.editor;
    desk.editor.use("select");
    const menu = await click(1);
    expect(chosen.numbers).toEqual([1]);
    expect(named(menu)).toEqual([
      "Properties",
      "Place more of these",
      "Choose all of this type",
      "Show in the Object Editor",
      "Cut",
      "Copy",
      "Paste",
      "Duplicate",
      "Hide",
      "Delete",
    ]);
    chosen.choose([1, 2]);
    run(await click(2), "Properties");
    expect(chosen.numbers).toEqual([1, 2]);
    expect(desk.editor.asksValues).toBe(true);
  });

  it("goes to the thing's object when it has one", async () => {
    const things = [footman(), footman({ number: 2, typeId: "uDNR" })];
    desk = await openTerrain({ things, objects: { unit: [entryOf("hfoo", "Footman")] } });
    desk.editor.use("select");
    // The list of units is not there the first time.
    run(await click(1), "Show in the Object Editor");
    expect(desk.shown).toEqual([["unit", "hfoo"]]);
    await desk.lists.caughtUp("unit");
    expect(named(await click(1), true)).toEqual([]);
    expect(named(await click(2), true)).toEqual(["Show in the Object Editor"]);
  });

  it("has only what works with nothing under the mouse", async () => {
    desk = await openTerrain();
    desk.editor.use("select");
    const menu = await click(0);
    expect(named(menu)).toEqual(["Cut", "Copy", "Paste", "Duplicate", "Hide", "Delete"]);
    expect(named(menu, true)).toEqual(["Cut", "Copy", "Duplicate", "Hide", "Delete"]);
  });

  it("is not there while something is pasted, which it puts away, nor with the other tools", async () => {
    desk = await openTerrain();
    const { clip } = desk.editor;
    desk.editor.use("select");
    clip.pasted = { columns: 0, rows: 0, things: [footman()] };
    flushSync();
    expect(await click(1)).toBeNull();
    expect(clip.pasting).toBe(false);
    desk.editor.use("ground");
    expect(await click(1)).toBeNull();
  });
});
