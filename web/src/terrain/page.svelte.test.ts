// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { Palette } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { entryOf } from "../lists/testing.ts";
import { fakeScreen, footman, regionMark } from "../mapView/testing.ts";
import { useFolder } from "../settings/testing.ts";
import { type Desk, type Given, openTerrain } from "./desk.svelte.testing.ts";
import { terrain } from "./index.ts";
import TerrainPage from "./TerrainPage.svelte";
import ToolsBar from "./ToolsBar.svelte";

let desk: Desk;
afterEach(() => {
  cleanup();
  desk.stop();
  vi.unstubAllGlobals();
});

async function open(given: Given = {}) {
  desk = await openTerrain(given);
  const { editor, lists, shell } = desk;
  render(ToolsBar, { editor, shell });
  render(TerrainPage, { editor, lists, shell });
  return editor;
}
const map = () => screen.getByRole("application", { name: "Map" });
const button = (name: string) => screen.getByRole("button", { name });
const dock = () => within(screen.getByRole("complementary", { name: "Terrain tools" }));

describe("the header's tools", () => {
  it("are put in the user's hand and away again, with a panel beside the map", async () => {
    const editor = await open();
    expect(screen.queryByRole("complementary")).toBeNull();
    await fireEvent.click(button("Cliffs"));
    expect([editor.tools.group, button("Cliffs").ariaPressed]).toEqual(["cliffs", "true"]);
    dock().getByRole("radio", { name: "Ramp" });
    await fireEvent.click(button("Cliffs"));
    expect(screen.queryByRole("complementary")).toBeNull();
  });

  it("have a menu for the whole map", async () => {
    const editor = await open();
    await fireEvent.click(button("Map size, tileset, replace, item tables…"));
    await fireEvent.click(await screen.findByRole("menuitem", { name: "Tileset…" }));
    expect(editor.dialog).toBe("tileset");
  });
});

describe("the minimap", () => {
  it("is as sharp as the screen, also once the window is on one of another scale", async () => {
    const moveTo = fakeScreen();
    await open();
    const minimap = screen.getByLabelText<HTMLCanvasElement>("Minimap");
    expect([minimap.width, minimap.height]).toEqual([168, 168]);
    moveTo(1.5);
    flushSync();
    expect([minimap.width, minimap.height]).toEqual([252, 252]);
  });
});

describe("the gizmo", () => {
  it("lies over the map with a part that says what the mouse would do, or does", async () => {
    const editor = await open();
    const { canvas } = editor.view;
    Object.assign(canvas, { width: 600, height: 600 });
    Object.defineProperties(canvas, {
      clientWidth: { value: 600 },
      clientHeight: { value: 600 },
      getBoundingClientRect: { value: () => new DOMRect(0, 0, 600, 600) },
    });
    editor.view.move({ x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: Math.PI / 2 });
    editor.use("select");
    flushSync();
    const parts = () => [...document.querySelectorAll("[data-part]")];
    const cursor = () => map().className.replace("h-full", "").trim();
    expect(parts()).toEqual([]);
    editor.chosen.choose([1]);
    flushSync();
    expect(parts()).toHaveLength(4);
    desk.move(300, 300);
    expect(cursor()).toBe("");
    desk.move(350, 300);
    expect(cursor()).toBe("cursor-move");
    desk.move(400, 300);
    expect(cursor()).toBe("cursor-grab");
    desk.press(400, 300);
    flushSync();
    expect(cursor()).toBe("cursor-grabbing");
    desk.release(400, 300);
  });
});

describe("the keys on the map", () => {
  it("move what is chosen with the arrows, and the view when nothing is", async () => {
    const editor = await open();
    editor.use("select");
    const press = (key: string) => fireEvent.keyDown(map().firstElementChild ?? map(), { key });
    await press("ArrowRight");
    expect(desk.sent).toEqual([]);
    editor.chosen.choose([1]);
    await press("ArrowRight");
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent[0]?.[0]).toBe("move");
  });

  it("let go of what is chosen with Esc, unless a dialog has it", async () => {
    const editor = await open({
      answers: { "terrain.tables": () => answered({ items: [], groups: [] }) },
    });
    editor.use("select");
    editor.chosen.choose([1]);
    editor.dialog = "itemTables";
    await screen.findByRole("dialog");
    await fireEvent.keyDown(screen.getByRole("dialog"), { key: "Escape" });
    await waitFor(() => expect(editor.dialog).toBeNull());
    expect(editor.chosen.numbers).toEqual([1]);
    flushSync();
    await fireEvent.keyDown(document.body, { key: "Escape" });
    expect(editor.chosen.numbers).toEqual([]);
  });

  it("are the commands' only when there is something for them to do", async () => {
    await open();
    const { commands } = terrain(desk.shell, desk.lists);
    const ready = commands.filter(({ ready }) => ready?.() ?? true).map(({ id }) => id);
    expect(ready).toEqual([
      ...["paste", "selectThings", "terrainTools", "placeDoodads", "placeUnits", "regionTools"],
      ...["cameraTools", "selectAll", "nextGrid", "nextPathing"],
    ]);
  });

  it("take the tools, and place what was chosen last of the same kind", async () => {
    const editor = await open();
    const { commands } = terrain(desk.shell, desk.lists);
    expect(commands.find(({ id }) => id === "placeUnits")?.keys).toEqual(["U"]);
    const { tools } = editor;
    editor.place("unit");
    tools.placeType("hfoo");
    editor.use("cameras");
    editor.place("unit");
    expect([tools.group, tools.placing.typeId]).toEqual(["place", "hfoo"]);
    editor.place("doodad");
    expect(tools.placing).toMatchObject({ kind: "doodad", typeId: "" });
  });
});

describe("the right button", () => {
  const press = async (to: number) => {
    const at = (clientX: number) => ({ button: 2, clientX, clientY: 0 });
    const canvas = map().firstElementChild as Element;
    await fireEvent(canvas, new MouseEvent("pointerdown", { bubbles: true, ...at(0) }));
    await fireEvent(canvas, new MouseEvent("pointerup", { bubbles: true, ...at(to) }));
    await fireEvent.contextMenu(canvas, at(to));
    return screen.queryByRole("menu") !== null;
  };

  it("opens the menu of a click, and of a drag only while the middle one moves the view", async () => {
    const editor = await open();
    editor.use("select");
    expect(await press(80)).toBe(true);
    await fireEvent.keyDown(screen.getByRole("menu"), { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());
    useFolder({ settings: '{"terrain.cameraControls": "touchpad"}' });
    const { camera } = editor.view;
    expect(await press(80)).toBe(false);
    expect(await press(2)).toBe(true);
    expect(editor.view.camera).toBe(camera);
  });
});

describe("a double click", () => {
  it("shows the properties of the thing chosen", async () => {
    const editor = await open();
    editor.use("select");
    await desk.hover(1);
    desk.press(0, 0);
    desk.release(0, 0);
    await fireEvent.dblClick(map());
    expect(editor.dialog).toBe("properties");
  });
});

describe("the panel beside the map", () => {
  const tile = (id: string, name: string, inMap: boolean) => ({ id, name, texture: "", inMap });

  it("has the map's tiles to paint with, and the others of its tileset", async () => {
    const palette: Palette = {
      tiles: [tile("Ldrt", "Dirt", true), tile("Lgrs", "Grass", false)],
      cliffs: [],
    };
    const editor = await open({ answers: { "terrain.palette": () => answered(palette) } });
    editor.use("ground");
    await waitFor(() => dock().getByRole("button", { name: "Dirt", pressed: true }));
    dock().getByText("1 of 64");
    await fireEvent.click(dock().getByRole("button", { name: "Grass" }));
    expect(editor.tools.tile).toBe("Lgrs");
  });

  it("says why the core could not say what there is", async () => {
    const editor = await open({
      answers: { "terrain.palette": () => refused("failed", "Broken.") },
    });
    editor.use("ground");
    await waitFor(() => expect(dock().getByRole("alert").textContent).toBe("Broken."));
  });

  it("has the types to place, those picked by chance too, of one kind at a time", async () => {
    const objects = {
      unit: [entryOf("hkni", "Knight"), entryOf("hfoo", "Footman")],
      doodad: [entryOf("LOtr", "Rock")],
    };
    const editor = await open({ objects });
    editor.use("place");
    const types = () =>
      dock()
        .getAllByRole("option")
        .map((row) => row.title);
    await waitFor(() => expect(types()).toHaveLength(4));
    expect(types()).toEqual(["Footman", "Knight", "Random Building", "Random Unit"]);
    await fireEvent.input(dock().getByRole("textbox", { name: "Name or id…" }), {
      target: { value: "kni" },
    });
    await fireEvent.click(dock().getByRole("option", { name: /Knight/ }));
    expect(editor.tools.placing).toEqual({ kind: "unit", typeId: "hkni", owner: 0 });
    await fireEvent.click(dock().getByRole("radio", { name: "Doodads" }));
    await waitFor(() => expect(types()).toEqual(["Rock"]));
    expect(editor.tools.placing.typeId).toBe("");
  });

  it("shows what the things chosen have in common, and changes all of them", async () => {
    const things = [
      footman({ facing: Math.PI / 2 }),
      footman({ number: 2, facing: Math.PI / 2, owner: 1 }),
      // Its type makes it half as large again as the map's file says.
      footman({ number: 3, kind: "doodad", facing: Math.PI / 2, scale: 2, scaleX: 3 }),
    ];
    const editor = await open({ things });
    editor.use("select");
    editor.chosen.choose([1, 2, 3]);
    flushSync();
    dock().getByRole("heading", { name: "3 things chosen" });
    expect(dock().getByRole("combobox", { name: "Player" }).textContent?.trim()).toBe("Several");
    const box = (name: string) => dock().getByRole<HTMLInputElement>("textbox", { name });
    expect([box("Facing").value, box("Scale").value]).toEqual(["90", "2"]);
    await fireEvent.input(box("Scale"), { target: { value: "20" } });
    await fireEvent.blur(box("Scale"));
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    const values = { scaleX: 10, scaleY: 10, scaleZ: 10 };
    expect(desk.sent).toEqual([["setProperties", { numbers: [3], values }]]);
  });

  it("shows the facing that is set, and steps from there, where the game turns a thing another way", async () => {
    // A wall set to 45 degrees, which the game turns to the nearest quarter.
    const wall = footman({ kind: "doodad", facing: Math.PI / 2, fileFacing: Math.PI / 4 });
    const editor = await open({ things: [wall] });
    editor.use("select");
    editor.chosen.choose([1]);
    flushSync();
    const box = dock().getByRole<HTMLInputElement>("textbox", { name: "Facing" });
    expect(box.value).toBe("45");
    await fireEvent.keyDown(box, { key: "ArrowUp" });
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["setProperties", { numbers: [1], values: { facing: 60 } }]]);
  });

  it("gives what is typed to what it was typed for, when the next click chooses another", async () => {
    const editor = await open({
      things: [footman(), footman({ number: 2, x: 200 })],
      regions: [regionMark(), regionMark({ number: 2, name: "Gate", left: 600, right: 900 })],
      answers: { "terrain.setRegion": () => answered(1) },
    });
    const typeInto = async (name: string, text: string) => {
      const box = dock().getByRole<HTMLInputElement>("textbox", { name });
      box.focus();
      await fireEvent.input(box, { target: { value: text } });
    };
    // The browser moves the focus once the page has had the press.
    const pressMap = async (x: number, y: number) => {
      desk.press(x, y);
      flushSync();
      (document.activeElement as HTMLElement | null)?.blur();
      desk.release(x, y);
      await waitFor(() => expect(editor.mouse.shows).toBeNull());
    };
    editor.use("select");
    editor.chosen.choose([1]);
    flushSync();
    await typeInto("Facing", "90");
    desk.under.number = 2;
    await pressMap(200, 0);
    expect(editor.chosen.numbers).toEqual([2]);
    expect(desk.sent).toEqual([["setProperties", { numbers: [1], values: { facing: 90 } }]]);
    editor.use("regions");
    editor.chosen.mark = { kind: "region", number: 1 };
    flushSync();
    await typeInto("Name", "North");
    await pressMap(700, 100);
    expect(editor.chosen.region?.number).toBe(2);
    expect(desk.sent.slice(1)).toEqual([["setRegion", { number: 1, name: "North" }]]);
  });

  it("names the player of a unit that the map does not have", async () => {
    const editor = await open({ things: [footman({ owner: 11 })] });
    editor.use("select");
    editor.chosen.choose([1]);
    flushSync();
    const player = dock().getByRole("combobox", { name: "Player" });
    expect(player.textContent?.trim()).toBe("Player 12");
  });

  it("marks a region's name that the core refuses", async () => {
    const answers = { "terrain.setRegion": () => refused("markName", "It is taken.") };
    const editor = await open({ answers });
    editor.use("regions");
    flushSync();
    await fireEvent.click(dock().getByRole("option", { name: "Spawn" }));
    const name = () => dock().getByRole<HTMLInputElement>("textbox", { name: "Name" });
    await fireEvent.input(name(), { target: { value: "Intro" } });
    await fireEvent.keyDown(name(), { key: "Enter" });
    await waitFor(() => expect(name().ariaInvalid).toBe("true"));
    expect([name().value, desk.said]).toEqual(["Intro", ["It is taken."]]);
  });
});
