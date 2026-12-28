// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { allMade, type MenuItem } from "../controls/index.ts";
import { entryOf } from "../lists/testing.ts";
import { cameraMark, footman, regionMark } from "../mapView/testing.ts";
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
    desk = await openTerrain({ regions: [], cameras: [] });
    desk.editor.use("select");
    const menu = await click(0);
    expect(named(menu)).toEqual(["Cut", "Copy", "Paste", "Duplicate", "Hide", "Delete"]);
    expect(named(menu, true)).toEqual(["Cut", "Copy", "Duplicate", "Hide", "Delete"]);
  });

  it("is of the region whose border is under the mouse", async () => {
    const gate = regionMark({ number: 2, name: "Gate", left: 1024, right: 2048, top: 512 });
    desk = await openTerrain({ regions: [regionMark(), gate] });
    const { chosen, view } = desk.editor;
    chosen.mark = { kind: "region", number: 1 };
    const found = { thing: null, camera: null, region: gate };
    view.under = ({ clientX, clientY }) => ({ ...found, ground: [clientX, clientY, 0] });
    // On the left border of Gate.
    desk.move(1024, 256);
    await new Promise(requestAnimationFrame);
    run(menuOf(desk.editor, desk.shell, desk.lists), "Delete");
    await allMade();
    expect(desk.sent).toEqual([["removeMarks", { regions: [2], cameras: [] }]]);
  });

  it("keeps the regions chosen with the one under the mouse, and is of a camera's cross too", async () => {
    const gate = regionMark({ number: 2, left: 640, right: 900 });
    desk = await openTerrain({
      regions: [regionMark(), gate],
      cameras: [cameraMark({ x: -500 })],
    });
    const { chosen } = desk.editor;
    chosen.chooseRegions([1, 2]);
    const menuAt = async (x: number, y: number) => {
      desk.move(x, y);
      await new Promise(requestAnimationFrame);
      return menuOf(desk.editor, desk.shell, desk.lists);
    };
    await menuAt(640, 256);
    expect(chosen.regions.map(({ number }) => number)).toEqual([1, 2]);
    await menuAt(-490, 0);
    expect(chosen.camera?.number).toBe(1);
  });

  it("is of what is under the mouse once the wheel has zoomed", async () => {
    desk = await openTerrain({ things: [footman(), footman({ number: 2, x: 512 })] });
    const { editor } = desk;
    await desk.hover(1);
    // The view moves, and the other one comes to lie under the mouse, which stays where it is.
    desk.under.number = 2;
    editor.view.move({ ...editor.view.camera, distance: 3000 });
    await vi.waitFor(() => expect(editor.mouse.over).toEqual({ what: "thing", number: 2 }));
    run(menuOf(editor, desk.shell, desk.lists), "Delete");
    await allMade();
    expect(desk.sent.at(-1)).toEqual(["remove", { numbers: [2] }]);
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
