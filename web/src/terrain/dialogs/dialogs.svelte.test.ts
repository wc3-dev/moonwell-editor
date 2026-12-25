// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { MapTables, Scene, ThingProperties, TilesetView } from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { entryOf } from "../../lists/testing.ts";
import { footman } from "../../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "../desk.svelte.testing.ts";
import type { TerrainDialog } from "../terrain.svelte.ts";
import Dialogs from "./Dialogs.svelte";
import { propertiesOf } from "./testing.ts";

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

  it("is sent with what is typed, once it is applied", async () => {
    await open("bounds", { scene: { bounds } });
    screen.getByText("The map becomes 16 × 16 tiles, 14 × 14 of them playable.");
    await type("Left", "32");
    await fireEvent.blur(box("Left"));
    screen.getByText("The map becomes 48 × 16 tiles, 46 × 14 of them playable.");
    expect(desk.sent).toEqual([]);
    await press("Apply");
    await closed();
    const added = { addLeft: 32, addBottom: 0, addRight: 0, addTop: 0 };
    expect(desk.sent).toEqual([["setBounds", { ...added, ...outside }]]);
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
    await type("Top", "3", 1);
    await fireEvent.blur(box("Top", 1));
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

const tile = (id: string, name: string) => ({ id, name, texture: "", inMap: true });
const tileset: TilesetView = {
  tileset: "L",
  tiles: [
    { id: "Ldrt", corners: 5 },
    { id: "Lgrs", corners: 1 },
  ],
  cliffs: [{ id: "CLdi", corners: 1 }],
  tilesets: [{ letter: "L", name: "Lordaeron Summer", tiles: ["Ldrt", "Lgrs"], cliffs: ["CLdi"] }],
  allTiles: [tile("Ldrt", "Dirt"), tile("Lgrs", "Grass")],
  allCliffs: [{ id: "CLdi", name: "Dirt Cliff", texture: "", groundTile: "Ldrt" }],
};
const hasTileset = { "terrain.tileset": () => answered(tileset) };

describe("the tileset", () => {
  it("is sent with what the ground gets for a tile taken off", async () => {
    await open("tileset", { answers: hasTileset });
    await screen.findByText("Dirt");
    await fireEvent.click(screen.getAllByRole("button", { name: "Take out" })[0] as Element);
    // Some of the ground has it.
    screen.getByRole("region", { name: "Taken off the list, and what the ground gets instead" });
    await press("Apply");
    await closed();
    const plan = { tileset: "L", tiles: ["Lgrs"], cliffs: ["CLdi"] };
    expect(desk.sent).toEqual([
      ["setTileset", { ...plan, replaceTiles: { Ldrt: "Lgrs" }, replaceCliffs: {} }],
    ]);
  });
});

describe("a tile", () => {
  it("is replaced where the user chose, and the dialog says how much of it", async () => {
    const answers = { ...hasTileset, "terrain.replaceTiles": () => answered(5) };
    await open("replaceTiles", { answers });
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
});

describe("the things of a type", () => {
  it("are replaced among those chosen, or on the whole map", async () => {
    const things = [footman(), footman({ number: 2 }), footman({ number: 3 })];
    const objects = { unit: [entryOf("hfoo", "Footman"), entryOf("hkni", "Knight")] };
    const answers = { "terrain.replaceThings": () => answered(2) };
    await open("replaceThings", { things, objects, answers }, [1, 2]);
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

describe("the map's tables", () => {
  const tables: MapTables = { items: [{ number: 4, name: "Boss", sets: [] }], groups: [] };
  const answers = { "terrain.tables": () => answered(tables) };

  it("get another one, with a number of its own", async () => {
    await open("itemTables", { answers });
    await screen.findByRole("option", { name: "Boss" });
    await press("Add");
    expect(box("Name").value).toBe("Item Table 6");
    await type("Name", "Camp");
    await fireEvent.blur(box("Name"));
    await press("Add a set");
    await press("Apply");
    await closed();
    const added = { number: 5, name: "Camp", sets: [{ items: [{ id: "", percent: 100 }] }] };
    expect(desk.sent).toEqual([["setTables", { items: [...tables.items, added], groups: [] }]]);
  });

  it("have random groups, with a line for each thing they can be", async () => {
    await open("randomGroups", { answers });
    await screen.findByText("The map has no random groups.");
    await press("Add");
    await type("Chance in percent", "60");
    await fireEvent.blur(box("Chance in percent"));
    await screen.findByText("40% for nothing");
    await press("Add a line");
    await press("Add a position");
    await press("Apply");
    await closed();
    const lines = [
      { percent: 60, ids: ["", ""] },
      { percent: 40, ids: ["", ""] },
    ];
    const group = { number: 0, name: "Random Group 1", positions: ["unit", "unit"], lines };
    expect(desk.sent).toEqual([["setTables", { items: tables.items, groups: [group] }]]);
  });

  it("give a new one no number that is in use, though the one that has it was deleted", async () => {
    await open("itemTables", { answers });
    await screen.findByRole("option", { name: "Boss" });
    await press("Delete");
    await press("Add");
    await press("Apply");
    await closed();
    const added = { number: 5, name: "Item Table 6", sets: [] };
    expect(desk.sent).toEqual([["setTables", { items: [added], groups: [] }]]);
  });
});

describe("the properties", () => {
  const show = async (given: Partial<ThingProperties>, chosen = [1], more: Given = {}) => {
    const answers = {
      "terrain.properties": () => answered(propertiesOf(given)),
      "terrain.tables": () => answered({ items: [], groups: [] }),
    };
    const things = [footman(), footman({ number: 2 })];
    await open("properties", { things, answers, ...more }, chosen);
    await screen.findByRole("combobox", { name: given.kind === "item" ? "Class" : "Player" });
  };

  it("go to all of the things chosen, but not where they stand", async () => {
    await show({ health: 50 }, [1, 2]);
    screen.getByText("What you change goes to all of them. The values shown are those of Footman.");
    expect(screen.queryByRole("textbox", { name: "X" })).toBeNull();
    expect(box("Life in percent").value).toBe("50");
    // An empty box is for what the type has.
    expect([box("Mana").value, box("Mana").placeholder]).toEqual(["", "its type's"]);
    await type("Life in percent", "");
    await fireEvent.blur(box("Life in percent"));
    await press("Apply");
    await closed();
    expect(desk.sent).toEqual([["setProperties", { numbers: [1, 2], values: { health: -1 } }]]);
  });

  it("offer the classes a placed random item can have, and name the one it has", async () => {
    const random = { from: "any", level: 3, class: 7, group: 0, position: 0 } as const;
    await show({ kind: "item", typeId: "iDNR", random: { ...random, list: [] } }, [1]);
    const picked = screen.getByRole("combobox", { name: "Class" });
    expect(picked.textContent).toContain("Equipment");
    await fireEvent.click(picked);
    const names = (await screen.findAllByRole("option")).map((each) => each.textContent?.trim());
    expect(names).toEqual([
      "Permanent",
      "Charged",
      "Power up",
      "Artifact",
      "Purchasable",
      "Campaign",
      "Miscellaneous",
      "Any class",
    ]);
  });

  it("ask for the type of what is added at once", async () => {
    const objects = {
      unit: [entryOf("nmrk", "Goblin Merchant")],
      ability: [entryOf("Adef", "Defend")],
    };
    const random = { from: "list", level: -1, class: 8, group: 0, position: 0 } as const;
    await show({ typeId: "bDNR", random: { ...random, list: [] } }, [1], { objects });
    await press("Add a type");
    const search = await screen.findByPlaceholderText(/^Search units/);
    await waitFor(() => expect(document.activeElement).toBe(search));
    await fireEvent.input(search, { target: { value: "merchant" } });
    await waitFor(() => {
      const row = screen.getByText("nmrk").closest("[role=option]");
      expect(row?.getAttribute("aria-selected")).toBe("true");
    });
    await fireEvent.keyDown(search, { key: "Enter" });
    screen.getByRole("button", { name: "Type: Goblin Merchant" });
    await press("Apply");
    await closed();
    const list = [{ id: "nmrk", percent: 100 }];
    const sent = { numbers: [1], values: { random: { ...random, list } } };
    expect(desk.sent).toEqual([["setProperties", sent]]);
    cleanup();

    await show({ abilities: [] }, [1], { objects });
    await press("Add an ability");
    await screen.findByPlaceholderText(/^Search abilities/);
  });

  it("leave out an ability that was added and not picked", async () => {
    const held = { id: "Adef", autocast: false, level: 1 };
    await show({ abilities: [held] });
    await press("Add an ability");
    await press("Apply");
    await closed();
    const sent = { numbers: [1], values: { abilities: [held] } };
    expect(desk.sent).toEqual([["setProperties", sent]]);
  });

  it("give a start location only to a player who has none", async () => {
    const players = [
      { number: 0, name: "Red" },
      { number: 1, name: "Blue" },
      { number: 2, name: "Teal" },
      { number: 24, name: "Neutral Hostile" },
    ];
    const start = { kind: "startLocation", typeId: "sloc" } as const;
    const things = [footman(start), footman({ ...start, number: 2, owner: 1 })];
    const answers = {
      "terrain.properties": () => answered(propertiesOf(start)),
      "terrain.tables": () => answered({ items: [], groups: [] }),
      "terrain.players": () => answered(players),
    };
    await show(start, [1], { things, answers });
    const owner = screen.getByRole("combobox", { name: "Player" });
    await waitFor(() => expect(owner.textContent).toContain("Red"));
    await fireEvent.click(owner);
    const names = (await screen.findAllByRole("option")).map((each) => each.textContent?.trim());
    expect(names).toEqual(["Red", "Teal"]);
  });

  it("have a hero's level and attributes", async () => {
    await show({ typeId: "Hpal", level: 3 });
    expect([box("Level").value, box("Strength").value]).toEqual(["3", ""]);
    expect(screen.queryByRole("textbox", { name: "Gold" })).toBeNull();
  });

  it("have a mine's gold, also that of a type made from it", async () => {
    const objects = { unit: [entryOf("n000", "Rich Mine", { baseId: "ngol" })] };
    await show({ typeId: "n000", gold: 9000 }, [1], { objects });
    await waitFor(() => expect(box("Gold").value).toBe("9000"));
  });
});
