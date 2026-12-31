// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered } from "../../bridge/testing.ts";
import { entryOf } from "../../lists/testing.ts";
import { footman } from "../../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "../desk.svelte.testing.ts";
import { hasTileset, tileset } from "../mapSettings/testing.ts";
import type { TerrainDialog } from "../terrain.svelte.ts";
import Dialogs from "./Dialogs.svelte";

let desk: Desk;
afterEach(() => {
  desk.stop();
  cleanup();
  vi.unstubAllGlobals();
});

/** Opens a dialog of a map, once some of its things are chosen. */
async function open(dialog: TerrainDialog, given: Given = {}, chosen: number[] = []) {
  desk = await openTerrain(given);
  desk.editor.use("select");
  desk.editor.chosen.choose(chosen);
  desk.editor.dialog = dialog;
  render(Dialogs, { editor: desk.editor, lists: desk.lists });
  await screen.findByRole("dialog");
}
const box = (name: string, at = 0) =>
  screen.getAllByRole<HTMLInputElement>("textbox", { name })[at] as HTMLInputElement;
const type = (name: string, text: string, at = 0) =>
  fireEvent.input(box(name, at), { target: { value: text } });
const press = (name: string) => fireEvent.click(screen.getByRole("button", { name }));
const check = (name: string) => fireEvent.click(screen.getByRole("checkbox", { name }));

describe("a tile", () => {
  it("is replaced where the user chose, and the dialog says how much of it", async () => {
    const answers = { ...hasTileset, "terrain.replaceTiles": () => answered(5) };
    await open("findReplace", { answers });
    const area = { left: 1, bottom: 1, right: 4, top: 4 };
    desk.editor.chosen.area = area;
    flushSync();
    await screen.findByText("Dirt · 5 corners");
    await check("Swap");
    await press("Replace");
    expect((await screen.findByRole("status")).textContent).toBe("5 corners changed.");
    await check("Selected area only");
    await press("Replace");
    await waitFor(() => expect(desk.sent).toHaveLength(2));
    const what = { from: "Ldrt", to: "Lgrs", cliffs: false, swap: true };
    expect(desk.sent).toEqual([
      ["replaceTiles", { ...what, area }],
      ["replaceTiles", { ...what, area: null }],
    ]);
  });

  it("or a cliff type is, whichever is picked", async () => {
    const answers = { ...hasTileset, "terrain.replaceTiles": () => answered(1) };
    await open("findReplace", { answers });
    await fireEvent.click(screen.getByRole("radio", { name: "Cliff types" }));
    await screen.findByText("Dirt Cliff · 1 corner");
    await press("Replace");
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    const what = { from: "CLdi", to: "CLgr", cliffs: true, swap: false, area: null };
    expect(desk.sent).toEqual([["replaceTiles", what]]);
  });
});

describe("the things of a type", () => {
  it("are replaced among those chosen, or on the whole map", async () => {
    const things = [footman(), footman({ number: 2 }), footman({ number: 3 })];
    const objects = { unit: [entryOf("hfoo", "Footman"), entryOf("hkni", "Knight")] };
    const answers = { "terrain.replaceThings": () => answered(2) };
    await open("findReplace", { things, objects, answers }, [1, 2]);
    // It begins with the type of what is chosen.
    await screen.findByRole("button", { name: "Replace: Footman" });
    screen.getByText("2 on the map");
    await press("With: Choose…");
    const search = await screen.findByPlaceholderText("Search units by name or id…");
    await fireEvent.input(search, { target: { value: "kni" } });
    await fireEvent.click(await screen.findByRole("option", { name: /Knight/ }));
    await press("Replace");
    expect((await screen.findByRole("status")).textContent).toBe("2 things changed.");
    await check("Selected things only");
    screen.getByText("3 on the map");
    await press("Replace");
    await waitFor(() => expect(desk.sent).toHaveLength(2));
    const what = { kind: "unit", from: "hfoo", to: "hkni", swap: false, vary: false };
    expect(desk.sent).toEqual([
      ["replaceThings", { ...what, numbers: [1, 2] }],
      ["replaceThings", { ...what, numbers: null }],
    ]);
  });
});

describe("the whole ground", () => {
  it("is given heights only where the user chose", async () => {
    await open("heights", { answers: { "terrain.resetHeights": () => answered(16) } });
    const area = { left: 1, bottom: 1, right: 4, top: 4 };
    desk.editor.chosen.area = area;
    flushSync();
    await type("By chance up to", "900");
    await fireEvent.blur(box("By chance up to"));
    await press("Reset");
    await screen.findByText("16 corners changed.");
    expect(desk.sent).toEqual([["resetHeights", { height: 0, noise: 512, area }]]);
  });

  it("has every doodad put on it", async () => {
    await open("heights");
    await press("Drop all doodads and destructibles to ground");
    await screen.findByText("Every doodad and destructible is on the ground.");
    expect(desk.sent).toEqual([["settle", { numbers: null }]]);
  });

  it("changes nothing outside the terrain chosen while that is what is ticked", async () => {
    const things = [footman({ kind: "doodad" }), footman({ number: 2, kind: "doodad", x: 900 })];
    await open("heights", { things });
    desk.editor.chosen.area = { left: 7, bottom: 7, right: 9, top: 9 };
    flushSync();
    const move = () => screen.getByRole<HTMLButtonElement>("button", { name: "Move" });
    expect(move().disabled).toBe(true);
    await press("Drop all doodads and destructibles to ground");
    await waitFor(() => expect(desk.sent).toEqual([["settle", { numbers: [1] }]]));
    await check("Selected area only");
    await waitFor(() => expect(move().disabled).toBe(false));
  });
});

describe("a map that lists a tile twice", () => {
  const twice = { ...tileset, tiles: [...tileset.tiles, { id: "Ldrt", corners: 2 }] };
  const answers = { "terrain.tileset": () => answered(twice) };

  it("has it once in Find and Replace", async () => {
    await open("findReplace", { answers });
    await screen.findByText("Dirt · 7 corners");
  });
});
