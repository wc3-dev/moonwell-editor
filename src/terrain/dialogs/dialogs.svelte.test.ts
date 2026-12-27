// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { GraphicsMode, Scene, TilesetView } from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { entryOf } from "../../lists/testing.ts";
import { footman } from "../../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "../desk.svelte.testing.ts";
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
const closed = () => waitFor(() => expect(desk.editor.dialog).toBeNull());

/** Every tile is played on but those at the edge of a map of 16 by 16. */
const bounds: Scene["bounds"] = {
  playable: { left: -896, bottom: -896, right: 896, top: 896 },
  camera: { left: 0, bottom: 0, right: 0, top: 0 },
};

describe("the map's size", () => {
  const outside = { left: 1, bottom: 1, right: 1, top: 1 };

  const added = (left: number, bottom: number, right: number, top: number) => ({
    addLeft: left,
    addBottom: bottom,
    addRight: right,
    addTop: top,
  });
  /** Drags an edge or a corner so many pixels, of which a tile has 18.15. */
  async function drag(grip: string, x: number, y: number): Promise<void> {
    const at = document.querySelector(`[data-grip="${grip}"]`) as Element;
    await fireEvent.pointerDown(at, { button: 0, clientX: 100, clientY: 100 });
    await fireEvent.pointerMove(at, { clientX: 100 + x, clientY: 100 + y });
    await fireEvent.pointerUp(at);
    // It is let go: the pointer goes on without it.
    await fireEvent.pointerMove(at, { clientX: 0, clientY: 0 });
  }

  it("is dragged with its ratio locked until the user unlocks it", async () => {
    await open("bounds", { scene: { bounds } });
    const lock = screen.getByRole("button", { name: "Keep the ratio of width to height" });
    expect(lock.getAttribute("aria-pressed")).toBe("true");
    screen.getByText("14 × 14 tiles are played on.");
    await drag("1 0", 290, 0);
    expect([box("Width").value, box("Height").value]).toEqual(["32", "32"]);
    screen.getByText("30 × 30 tiles are played on.");
    await fireEvent.click(lock);
    // The map is shown smaller now, so that the frame fits.
    await drag("0 1", 0, -313);
    expect([box("Width").value, box("Height").value]).toEqual(["32", "64"]);
    expect(desk.sent).toEqual([]);
    await press("Apply");
    await closed();
    expect(desk.sent).toEqual([["setBounds", { ...added(0, 8, 16, 40), ...outside }]]);
  });

  it("is sent with what is typed, once it is applied", async () => {
    await open("bounds", { scene: { bounds } });
    await type("Width", "64");
    await fireEvent.blur(box("Width"));
    expect(box("Height").value).toBe("64");
    await type("Left", "4");
    await fireEvent.blur(box("Left"));
    screen.getByText("59 × 62 tiles are played on.");
    await press("Apply");
    await closed();
    const margins = { ...outside, left: 4 };
    expect(desk.sent).toEqual([["setBounds", { ...added(24, 24, 24, 24), ...margins }]]);
  });

  it("says that what stands on ground that goes is removed", async () => {
    const wide = { playable: { ...bounds?.playable, right: 7040 }, camera: bounds?.camera };
    await open("bounds", { scene: { bounds: wide as Scene["bounds"], columns: 65 } });
    const warns = () => screen.queryByText(/is removed with it/);
    expect(warns()).toBeNull();
    await press("Keep the ratio of width to height");
    await type("Width", "32");
    await fireEvent.blur(box("Width"));
    expect(warns()).toBeTruthy();
  });

  it("is sent with what an arrow beside a number has just set", async () => {
    await open("bounds", { scene: { bounds } });
    await fireEvent.click(screen.getAllByRole("button", { name: "One more" })[0] as Element);
    const apply = screen.getByRole("button", { name: "Apply" });
    await fireEvent.pointerDown(apply);
    await fireEvent.click(apply);
    await closed();
    expect(desk.sent).toHaveLength(1);
  });

  it("stays open with what is wrong when it is refused", async () => {
    const answers = { "terrain.setBounds": () => refused("badSize", "That is too small.") };
    await open("bounds", { scene: { bounds }, answers });
    await type("Top", "3");
    await fireEvent.blur(box("Top"));
    await press("Apply");
    expect((await screen.findByRole("alert")).textContent).toBe("That is too small.");
    expect(desk.editor.dialog).toBe("bounds");
  });

  it("is not sent when nothing was changed", async () => {
    await open("bounds", { scene: { bounds } });
    await press("Apply");
    await closed();
    expect(desk.sent).toEqual([]);
  });

  it("cannot be another in a map without its info file", async () => {
    await open("bounds", { scene: { bounds: null } });
    screen.getByText("The map has no info file, so its bounds are not known.");
    expect(screen.getByRole<HTMLButtonElement>("button", { name: "Apply" }).disabled).toBe(true);
  });
});

const everyMode: GraphicsMode[] = ["sd", "hd", "de"];
const tile = (id: string, name: string, modes = everyMode) => ({
  id,
  name,
  texture: "",
  inMap: true,
  buildable: true,
  modes,
});
const tileset: TilesetView = {
  tileset: "L",
  tiles: [
    { id: "Ldrt", corners: 5 },
    { id: "Lgrs", corners: 1 },
  ],
  cliffs: [
    { id: "CLdi", corners: 1 },
    { id: "CLgr", corners: 0 },
  ],
  tilesets: [
    {
      letter: "L",
      name: "Lordaeron Summer",
      tiles: ["Ldrt", "Lgrs"],
      cliffs: ["CLdi"],
      modes: ["sd", "hd", "de"],
    },
  ],
  allTiles: [tile("Ldrt", "Dirt"), tile("Lgrs", "Grass", ["hd", "de"])],
  allCliffs: [
    { id: "CLdi", name: "Dirt Cliff", texture: "", groundTile: "Ldrt", modes: ["de"] },
    { id: "CLgr", name: "Grass Cliff", texture: "", groundTile: "Lgrs", modes: everyMode },
  ],
};
const hasTileset = { "terrain.tileset": () => answered(tileset) };

describe("the tileset", () => {
  it("marks the textures that Classic graphics do not have", async () => {
    await open("tileset", { answers: hasTileset });
    await screen.findByText("Dirt");
    const listed = screen.getAllByRole("listitem").map((each) => {
      return each.textContent?.trim().replace(/\s+/g, " ");
    });
    expect(listed).toEqual(["Dirt 5", "Grass HD 1", "Dirt Cliff DE 1", "Grass Cliff 0"]);
  });

  it("is sent with what the ground gets for a tile taken off", async () => {
    await open("tileset", { answers: hasTileset });
    await screen.findByText("Dirt");
    await fireEvent.click(screen.getAllByRole("button", { name: "Take out" })[0] as Element);
    // Some of the ground has it.
    screen.getByRole("region", { name: "Taken off the list, and what the ground gets instead" });
    await press("Apply");
    await closed();
    const plan = { tileset: "L", tiles: ["Lgrs"], cliffs: ["CLdi", "CLgr"] };
    expect(desk.sent).toEqual([
      ["setTileset", { ...plan, replaceTiles: { Ldrt: "Lgrs" }, replaceCliffs: {} }],
    ]);
  });
});

describe("a tile", () => {
  it("is replaced where the user chose, and the dialog says how much of it", async () => {
    const answers = { ...hasTileset, "terrain.replaceTiles": () => answered(5) };
    await open("findReplace", { answers });
    const area = { left: 1, bottom: 1, right: 4, top: 4 };
    desk.editor.chosen.area = area;
    flushSync();
    await screen.findByText("Dirt · 5 corners");
    await check("Swap the two");
    await press("Replace");
    expect((await screen.findByRole("status")).textContent).toBe("5 corners changed.");
    await check("Only in the terrain chosen");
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
    await check("Only among the things chosen");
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
    await press("Put every doodad and destructible on the ground");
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
    await press("Put every doodad and destructible on the ground");
    await waitFor(() => expect(desk.sent).toEqual([["settle", { numbers: [1] }]]));
    await check("Only in the terrain chosen");
    await waitFor(() => expect(move().disabled).toBe(false));
  });
});

describe("a map that lists a tile twice", () => {
  const twice = { ...tileset, tiles: [...tileset.tiles, { id: "Ldrt", corners: 2 }] };
  const answers = { "terrain.tileset": () => answered(twice) };

  it("has it once in Modify Tileset, with the corners of both", async () => {
    await open("tileset", { answers });
    await screen.findByText("Dirt Cliff");
    const [first, ...others] = screen.getAllByRole("listitem").map((each) => each.textContent);
    expect(first?.trim().replace(/\s+/g, " ")).toBe("Dirt 7");
    expect(others).toHaveLength(3);
  });

  it("has it once in Find and Replace", async () => {
    await open("findReplace", { answers });
    await screen.findByText("Dirt · 7 corners");
  });
});

describe("the map's size, while the map is read", () => {
  it("is not said to be unknown, and has its ratio locked then", async () => {
    desk = await openTerrain({ scene: { bounds } });
    desk.openAnother();
    desk.editor.dialog = "bounds";
    render(Dialogs, { editor: desk.editor, lists: desk.lists });
    await screen.findByRole("dialog");
    expect(screen.queryByText(/has no info file/)).toBeNull();
    screen.getByText("Drawing the map…");
    const lock = await screen.findByRole("button", { name: "Keep the ratio of width to height" });
    expect(lock.getAttribute("aria-pressed")).toBe("true");
  });

  it("is said to be unknown once the map is there without it", async () => {
    await open("bounds");
    screen.getByText(/has no info file/);
  });
});

describe("a dialog that is closed while its edit runs", () => {
  it.each(["heights", "bounds"] as const)("leaves %s alone that is open by then", async (next) => {
    await open("bounds", { scene: { bounds } });
    await type("Width", "64");
    await fireEvent.blur(box("Width"));
    // The map takes its time to be drawn.
    let drawn = () => {};
    vi.spyOn(desk.editor.drawn, "caughtUp").mockReturnValue(
      new Promise((done) => {
        drawn = done;
      }),
    );
    await press("Apply");
    await press("Cancel");
    flushSync();
    desk.editor.dialog = next;
    flushSync();
    drawn();
    await new Promise((done) => setTimeout(done, 20));
    expect(desk.editor.dialog).toBe(next);
  });
});
