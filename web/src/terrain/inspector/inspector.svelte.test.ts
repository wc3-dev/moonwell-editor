// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type {
  MapTables,
  RandomPick,
  SharedProperties,
  ThingProperties,
} from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { entryOf } from "../../lists/testing.ts";
import { footman, limitsOf, regionMark } from "../../mapView/testing.ts";
import { areas, type Desk, type Given, openTerrain, showAreas } from "../desk.svelte.testing.ts";
import { sharedOf } from "./testing.ts";

let desk: Desk;
afterEach(() => {
  cleanup();
  desk.stop();
  vi.unstubAllGlobals();
});

const inspector = () => areas.inspector();
const box = (name: string) => inspector().getByRole<HTMLInputElement>("textbox", { name });
const press = (name: string) => fireEvent.click(inspector().getByRole("button", { name }));

const list = (name: string) => inspector().getByRole("combobox", { name });
/** Picks one of a list. */
async function pick(name: string, option: string): Promise<void> {
  await fireEvent.keyDown(list(name), { key: "Enter" });
  await fireEvent.pointerUp(await screen.findByRole("option", { name: option }));
  await waitFor(() => expect(screen.queryByRole("option")).toBeNull());
}
/** What a list offers. */
async function optionsOf(name: string): Promise<(string | undefined)[]> {
  await fireEvent.keyDown(list(name), { key: "Enter" });
  const names = (await screen.findAllByRole("option")).map((each) => each.textContent?.trim());
  await fireEvent.keyDown(document.activeElement ?? list(name), { key: "Escape" });
  await waitFor(() => expect(screen.queryByRole("option")).toBeNull());
  return names;
}
const differ = "Not all of them have these. What you change here, they all get.";
/** Any of a level. */
const anyOf = (level: number): RandomPick => ({
  from: "any",
  level,
  class: 8,
  group: 0,
  position: 0,
  list: [],
});

/** Shows the page with some things chosen, of which the core says these values. */
async function show(
  given: Partial<ThingProperties>,
  chosen = [1],
  more: Given & { shared?: Partial<SharedProperties> } = {},
) {
  const { shared, ...others } = more;
  desk = await openTerrain({
    things: [footman(), footman({ number: 2 })],
    ...others,
    answers: {
      "terrain.properties": () => answered(sharedOf(given, shared)),
      "terrain.tables": () => answered({ items: [], groups: [] }),
      ...others.answers,
    },
  });
  showAreas(desk);
  desk.editor.chosen.choose(chosen);
  flushSync();
  await waitFor(() =>
    expect(desk.editor.offers.properties.now({ numbers: chosen })).not.toBeNull(),
  );
  flushSync();
}

describe("the values of the things chosen", () => {
  it("go to all of them, but not where they stand", async () => {
    await show({ health: 50 }, [1, 2], { shared: { differ: ["facing"] } });
    inspector().getByText("2 selected");
    expect(inspector().queryByRole("textbox", { name: "X" })).toBeNull();
    expect(box("Life %").value).toBe("50");
    // An empty box is for what the type has, or where they differ.
    expect([box("Mana").value, box("Mana").placeholder]).toEqual(["", "its type's"]);
    expect([box("Facing").value, box("Facing").placeholder]).toEqual(["", "several"]);
    box("Life %").focus();
    await fireEvent.input(box("Life %"), { target: { value: "" } });
    await fireEvent.blur(box("Life %"));
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["setProperties", { numbers: [1, 2], values: { health: -1 } }]]);
  });

  it("tell the life of units from that of destructibles while both are chosen", async () => {
    const has = ["x", "y", "facing", "life", "health", "mana"] as const;
    await show({ life: 80, health: 50 }, [1, 2], { shared: { has: [...has], oneType: false } });
    expect(inspector().queryByRole("textbox", { name: "Life %" })).toBeNull();
    expect(box("Life % (destructibles)").value).toBe("80");
    const units = box("Life % (units)");
    expect(units.value).toBe("50");
    units.focus();
    await fireEvent.input(units, { target: { value: "25" } });
    await fireEvent.blur(units);
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["setProperties", { numbers: [1, 2], values: { health: 25 } }]]);
  });

  it("offer the classes a placed random item can have, and name the one it has", async () => {
    const random = { from: "any", level: 3, class: 7, group: 0, position: 0 } as const;
    await show({ kind: "item", typeId: "iDNR", random: { ...random, list: [] } });
    const picked = inspector().getByRole("combobox", { name: "Class" });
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

  it("ask for the type of what is added at once, and send it when it is picked", async () => {
    const objects = {
      unit: [entryOf("nmrk", "Goblin Merchant")],
      ability: [entryOf("Adef", "Defend")],
    };
    const random = { from: "list", level: -1, class: 8, group: 0, position: 0 } as const;
    await show({ typeId: "bDNR", random: { ...random, list: [] } }, [1], {
      objects,
      shared: { has: ["drops", "random"] },
    });
    await press("Add type");
    const search = await screen.findByPlaceholderText(/^Search units/);
    await waitFor(() => expect(document.activeElement).toBe(search));
    await fireEvent.input(search, { target: { value: "merchant" } });
    await waitFor(() => {
      const row = document.querySelector("[role=option]");
      expect(row?.getAttribute("aria-selected")).toBe("true");
    });
    expect(desk.sent).toEqual([]);
    await fireEvent.keyDown(search, { key: "Enter" });
    const list = [{ id: "nmrk", percent: 100 }];
    const sent = { numbers: [1], values: { random: { ...random, list } } };
    await waitFor(() => expect(desk.sent).toEqual([["setProperties", sent]]));
  });

  it("show an item as a field of an object does: it opens, and is taken out", async () => {
    const objects = { item: [entryOf("ratf", "Claws of Attack")] };
    await show({ items: [{ slot: 1, id: "ratf" }] }, [1], { objects });
    const slot = (number: number) =>
      within(inspector().getByRole("group", { name: `Slot ${number}` }));
    await waitFor(() => slot(2).getByText("Claws of Attack"));
    expect(slot(1).queryByText("Claws of Attack")).toBeNull();
    await press("Claws of Attack");
    expect(desk.shown).toEqual([["item", "ratf"]]);
    await press("Take Claws of Attack out");
    const sent = { numbers: [1], values: { items: [] } };
    await waitFor(() => expect(desk.sent).toEqual([["setProperties", sent]]));
  });

  it("have abilities, one of which waits for its type and can be left out until then", async () => {
    const abilities = [{ id: "Adef", autocast: false, level: 1 }];
    await show({ abilities }, [1], { objects: { ability: [entryOf("Adef", "Defend")] } });
    await press("Add ability");
    await screen.findByPlaceholderText(/^Search abilities/);
    inspector().getByRole("group", { name: "Ability 2" });
    await press("Take out");
    expect(inspector().queryByRole("group", { name: "Ability 2" })).toBeNull();
    expect(desk.sent).toEqual([]);
    await press("Autocast");
    const values = { abilities: [{ id: "Adef", autocast: true, level: 1 }] };
    await waitFor(() => expect(desk.sent).toEqual([["setProperties", { numbers: [1], values }]]));
  });

  it("stay closed where the user closed them, from one thing to the next", async () => {
    await show({}, [1]);
    await press("Items carried");
    expect(inspector().queryByRole("group", { name: "Slot 1" })).toBeNull();
    desk.editor.chosen.choose([2]);
    flushSync();
    const heading = await inspector().findByRole("button", { name: "Items carried" });
    expect(heading.ariaExpanded).toBe("false");
  });

  it("have a hero's level and attributes", async () => {
    const has = ["level", "strength", "agility", "intelligence", "health"] as const;
    await show({ typeId: "Hpal", level: 3 }, [1], { shared: { has: [...has] } });
    expect([box("Level").value, box("Strength").value]).toEqual(["3", ""]);
    expect(inspector().queryByRole("textbox", { name: "Gold" })).toBeNull();
  });

  it("have the gold, the colour and the region only of a unit for which the core names them", async () => {
    await show({ typeId: "ugol", gold: 9000 }, [1], { shared: { has: ["health", "gold"] } });
    expect(box("Gold").value).toBe("9000");
    cleanup();
    desk.stop();
    // Made from a gold mine, but without its ability.
    const objects = { unit: [entryOf("n000", "Old Mine", { baseId: "ngol" })] };
    const things = [footman({ typeId: "n000" })];
    await show({ typeId: "n000" }, [1], { objects, things });
    box("Life %");
    expect(inspector().queryByRole("textbox", { name: "Gold" })).toBeNull();
    expect(inspector().queryByRole("combobox", { name: "Team colour" })).toBeNull();
    expect(inspector().queryByRole("combobox", { name: "Waygate to" })).toBeNull();
  });

  it("move what keeps to the grid to its next place with the arrows beside X, and others by less", async () => {
    const house = { typeId: "hhou", x: 256, y: 0 };
    const limits = limitsOf({ cellsX: 4, cellsY: 4 });
    await show(house, [1], { things: [footman({ ...house, limits })] });
    await fireEvent.keyDown(box("X"), { key: "ArrowDown" });
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["setProperties", { numbers: [1], values: { x: 192 } }]]);
    cleanup();
    desk.stop();
    await show({ x: 256 }, [1], { things: [footman({ x: 256 })] });
    await fireEvent.keyDown(box("X"), { key: "ArrowDown" });
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["setProperties", { numbers: [1], values: { x: 224 } }]]);
  });

  it("give all of them what the first drops, when that is picked from the list", async () => {
    const table = { number: 1, name: "Boss", sets: [] };
    await show({ dropTable: 1 }, [1, 2], {
      shared: { differ: ["drops"] },
      answers: { "terrain.tables": () => answered({ items: [table], groups: [] }) },
    });
    inspector().getByText(differ);
    expect(list("Type").textContent).toContain("several");
    await pick("Type", "Boss");
    const values = { dropTable: 1, drops: [] };
    await waitFor(() =>
      expect(desk.sent).toEqual([["setProperties", { numbers: [1, 2], values }]]),
    );
  });

  it("give all of them the sets that the first has, when its own are picked", async () => {
    const drops = [{ items: [{ id: "ratf", percent: 100 }] }];
    await show({ drops }, [1, 2], { shared: { differ: ["drops"] } });
    await pick("Type", "Custom sets");
    const values = { dropTable: -1, drops };
    await waitFor(() =>
      expect(desk.sent).toEqual([["setProperties", { numbers: [1, 2], values }]]),
    );
  });

  it.each([
    ["takes the set away", "Remove set"],
    ["takes its empty line out", "Take out"],
  ])("leave them what they drop when the user %s that was not whole yet", async (_, name) => {
    await show({}, [1, 2], { shared: { differ: ["drops"] } });
    await pick("Type", "Custom sets");
    await press(name);
    flushSync();
    expect(list("Type").textContent).toContain("several");
    expect(desk.sent).toEqual([]);
    // Asked for outright, that all drop nothing is sent.
    await pick("Type", "Nothing");
    const values = { dropTable: -1, drops: [] };
    await waitFor(() =>
      expect(desk.sent).toEqual([["setProperties", { numbers: [1, 2], values }]]),
    );
  });

  it("leave them the table that they drop from so too", async () => {
    const table = { number: 1, name: "Boss", sets: [] };
    await show({ dropTable: 1 }, [1, 2], {
      answers: { "terrain.tables": () => answered({ items: [table], groups: [] }) },
    });
    await pick("Type", "Custom sets");
    await press("Remove set");
    flushSync();
    expect([list("Type").textContent?.trim(), desk.sent]).toEqual(["Boss", []]);
  });

  it("give all of them what the first is picked from", async () => {
    const random = anyOf(5);
    for (const [name, option] of [
      ["From", "Any of a level"],
      ["Level", "5"],
    ] as const) {
      await show({ typeId: "uDNR", random }, [1, 2], {
        shared: { has: ["random"], differ: ["random"] },
      });
      expect(list(name).textContent).toContain("several");
      await pick(name, option);
      const sent = { numbers: [1, 2], values: { random } };
      await waitFor(() => expect(desk.sent).toEqual([["setProperties", sent]]));
      cleanup();
      desk.stop();
    }
  });

  it("have a random item picked from a position that holds items, and offer no other", async () => {
    const groupOf = (number: number, ...positions: ("unit" | "item")[]) => ({
      number,
      name: `Camp ${number}`,
      positions,
      lines: [],
    });
    const groups = [groupOf(0, "unit"), groupOf(1, "unit", "item", "item")];
    const random = anyOf(3);
    let now = random;
    const has = ["random" as const];
    await show({}, [1], {
      answers: {
        "terrain.tables": () => answered({ items: [], groups }),
        "terrain.properties": () =>
          answered(sharedOf({ kind: "item", typeId: "iDNR", random: now }, { has })),
        "terrain.setProperties": ({ values }: { values: { random: RandomPick } }) => {
          now = values.random;
          void desk.changed({});
          return answered();
        },
      },
    });
    await pick("From", "Random group");
    const picked = { ...random, from: "group", group: 1, position: 1 };
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["setProperties", { numbers: [1], values: { random: picked } }]]);
    await waitFor(() => list("Position"));
    expect(await optionsOf("Position")).toEqual(["2 · Items", "3 · Items"]);
    expect(await optionsOf("Group")).toEqual(["Camp 1"]);
  });

  it("offer a random unit no group that has only items", async () => {
    const group = { number: 0, name: "Shop", positions: ["item" as const], lines: [] };
    await show({ typeId: "uDNR", random: anyOf(3) }, [1], {
      shared: { has: ["random"] },
      answers: { "terrain.tables": () => answered({ items: [], groups: [group] }) },
    });
    expect(await optionsOf("From")).toEqual(["Any of a level", "Custom list"]);
  });

  it("do not ask for a type again when a redo brings its line back", async () => {
    let drops = [{ items: [{ id: "ratf", percent: 100 }] }];
    await show({}, [1], {
      objects: { item: [entryOf("ratf", "Claws of Attack")] },
      answers: {
        "terrain.properties": () => answered(sharedOf({ drops }, { has: ["drops"] })),
        "terrain.setProperties": ({ values }: { values: Partial<ThingProperties> }) => {
          drops = values.drops as typeof drops;
          void desk.changed({});
          return answered();
        },
      },
    });
    const before = drops;
    const search = () => screen.queryByPlaceholderText(/^Search items/);
    const lines = () => inspector().getAllByRole("textbox", { name: "Chance %" });
    await press("Add type");
    const typed = await screen.findByPlaceholderText(/^Search items/);
    await fireEvent.input(typed, { target: { value: "claws" } });
    await waitFor(() =>
      expect(document.querySelector("[role=option]")?.getAttribute("aria-selected")).toBe("true"),
    );
    await fireEvent.keyDown(typed, { key: "Enter" });
    await waitFor(() => expect(drops[0]?.items).toHaveLength(2));
    await waitFor(() => expect(search()).toBeNull());
    const after = drops;
    await waitFor(() => expect(lines()).toHaveLength(2));
    drops = before; // Ctrl+Z
    await desk.changed({});
    await waitFor(() => expect(lines()).toHaveLength(1));
    drops = after; // Ctrl+Y
    await desk.changed({});
    await waitFor(() => expect(lines()).toHaveLength(2));
    await new Promise((resolve) => setTimeout(resolve, 100));
    expect(search()).toBeNull();
  });

  it("say that they differ also while a line waits for its type", async () => {
    const abilities = [{ id: "AHbz", autocast: false, level: 3 }];
    await show({ typeId: "Hpal", abilities }, [1, 2], { shared: { differ: ["abilities"] } });
    inspector().getByText(differ);
    await press("Add ability");
    flushSync();
    expect(desk.sent).toEqual([]);
    inspector().getByText(differ);
  });

  it("say of one alone what it has, not that there are several", async () => {
    await show({ waygate: 7, variation: 7, variations: 3 }, [1], {
      regions: [],
      shared: { has: ["health", "waygate", "variation"] },
    });
    expect(list("Variation").textContent).toContain("8");
    expect(list("Waygate to").textContent).toContain("Missing region");
  });

  it.each([
    ["Player", "Red"],
    ["Team colour", "Red"],
    ["Acquisition", "Camp"],
    ["Waygate to", "Nowhere"],
    ["Variation", "2"],
  ])("say why the core refuses another: %s", async (name, option) => {
    await show({ owner: 1, waygate: 0, variations: 4 }, [1], {
      shared: { has: ["owner", "color", "health", "waygate", "variation"] },
      answers: {
        "terrain.players": () => answered([{ number: 0, name: "Red" }]),
        "terrain.setProperties": () => refused("terrainFile", "The units cannot be written."),
      },
    });
    await waitFor(() => expect(desk.editor.offers.players).toHaveLength(1));
    await pick(name, option);
    await waitFor(() => inspector().getByText("The units cannot be written."));
  });

  it("are no number that the map has no room for", async () => {
    await show({ mana: 5 });
    await fireEvent.input(box("Mana"), { target: { value: "3000000000" } });
    await fireEvent.keyDown(box("Mana"), { key: "Enter" });
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    const values = { mana: 2147483647 };
    expect(desk.sent).toEqual([["setProperties", { numbers: [1], values }]]);
  });

  it("give a start location only to a player who has none", async () => {
    const players = [
      { number: 0, name: "Red" },
      { number: 1, name: "Blue" },
      { number: 2, name: "Teal" },
      { number: 24, name: "Neutral Hostile" },
    ];
    const start = { kind: "startLocation", typeId: "sloc" } as const;
    await show(start, [1], {
      things: [footman(start), footman({ ...start, number: 2, owner: 1 })],
      answers: { "terrain.players": () => answered(players) },
      shared: { has: ["x", "y", "owner"] },
    });
    const owner = inspector().getByRole("combobox", { name: "Player" });
    await waitFor(() => expect(owner.textContent).toContain("Red"));
    await fireEvent.click(owner);
    const names = (await screen.findAllByRole("option")).map((each) => each.textContent?.trim());
    expect(names).toEqual(["Red", "Teal"]);
  });
});

describe("asking for the values", () => {
  it("puts the cursor in the first of them, once they are there", async () => {
    await show({}, [1], { shared: { has: ["x", "y", "facing"] } });
    desk.editor.chosen.choose([2]);
    desk.editor.editValues();
    flushSync();
    await waitFor(() => expect(document.activeElement).toBe(box("Facing")));
    expect(desk.editor.asksValues).toBe(false);
  });

  it("does so for a region too", async () => {
    await show({}, [], { regions: [regionMark()] });
    desk.editor.picks.mark({ kind: "region", number: 1 });
    desk.editor.editValues();
    flushSync();
    expect(document.activeElement).toBe(box("Name"));
  });
});

it("looks at a region, or takes it off the map, with the buttons a thing has for it", async () => {
  await show({}, [], { regions: [regionMark()] });
  desk.editor.picks.mark({ kind: "region", number: 1 });
  flushSync();
  const { camera } = desk.editor.view;
  expect([camera.x, camera.y]).not.toEqual([256, 256]);
  await press("Frame selection");
  expect([desk.editor.view.camera.x, desk.editor.view.camera.y]).toEqual([256, 256]);
  await press("Delete");
  await waitFor(() => expect(desk.sent).toHaveLength(1));
  expect(desk.sent).toEqual([["removeMarks", { regions: [1], cameras: [] }]]);
});

describe("the values of several regions", () => {
  it("are those that all can have, which one change gives to all of them", async () => {
    const rain = { id: "RAhr", name: "Rain" };
    await show({}, [], {
      regions: [regionMark(), regionMark({ number: 2, color: 0x102030, weather: "RAhr" })],
      answers: { "terrain.weathers": () => answered([rain]) },
    });
    desk.editor.picks.regions([1, 2]);
    flushSync();
    expect(inspector().getByText("2 regions")).toBeTruthy();
    expect(inspector().queryByRole("textbox", { name: "Name" })).toBeNull();
    expect(inspector().getByText("Different ones")).toBeTruthy();
    const color = inspector().getByRole("button", { name: "Colour" });
    color.focus();
    await press("Colour");
    const set = await screen.findByRole("button", { name: "Set" });
    await waitFor(() =>
      expect(screen.getByRole("dialog").contains(document.activeElement)).toBe(true),
    );
    await fireEvent.click(set);
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(document.activeElement).toBe(color);
    expect(desk.sent[0]).toEqual(["setRegions", { numbers: [1, 2], color: 0x8080ff }]);
  });
});

it("goes to the type in the Object Editor", async () => {
  await show({}, [1], { objects: { unit: [entryOf("hfoo", "Footman")] } });
  await press("Show in Object Editor");
  expect(desk.shown).toEqual([["unit", "hfoo"]]);
});

describe("the map's tables", () => {
  /** Shows the page over a core that keeps the tables it is given. */
  async function open(tables: MapTables) {
    let kept = tables;
    desk = await openTerrain({
      objects: { item: [entryOf("ratf", "Claws of Attack")] },
      answers: {
        "terrain.tables": () => answered(kept),
        "terrain.setTables": (given: MapTables) => {
          kept = given;
          void desk.changed({});
          return answered();
        },
      },
    });
    showAreas(desk);
    await waitFor(() => expect(desk.editor.tables.now).not.toBeNull());
    flushSync();
  }
  const sent = () => desk.sent.map(([, args]) => args as MapTables);
  const contents = () => areas.contents();
  const type = async (name: string, text: string) => {
    await fireEvent.input(box(name), { target: { value: text } });
    await fireEvent.blur(box(name));
  };
  const boss = { number: 4, name: "Boss", sets: [] };

  it("get another one, with a number of its own, whose name is asked for", async () => {
    await open({ items: [boss], groups: [] });
    await fireEvent.click(contents().getByRole("button", { name: "New item table", hidden: true }));
    await waitFor(() => expect(document.activeElement).toBe(box("Name")));
    expect(box("Name").value).toBe("Item Table 6");
    await type("Name", "Camp");
    await waitFor(() => expect(sent()).toHaveLength(2));
    expect(sent()[1]).toEqual({ items: [boss, { number: 5, name: "Camp", sets: [] }], groups: [] });
    contents().getByRole("treeitem", { name: "Camp" });
  });

  it("have sets of items, which wait for the first", async () => {
    await open({ items: [boss], groups: [] });
    await fireEvent.click(contents().getByRole("treeitem", { name: "Boss" }));
    await press("Add set");
    expect(sent()).toEqual([]);
    await press("Type: Nothing");
    const search = await screen.findByPlaceholderText(/^Search items/);
    await fireEvent.input(search, { target: { value: "claws" } });
    await waitFor(() => {
      const row = document.querySelector("[role=option]");
      expect(row?.getAttribute("aria-selected")).toBe("true");
    });
    await fireEvent.keyDown(search, { key: "Enter" });
    const sets = [{ items: [{ id: "ratf", percent: 100 }] }];
    await waitFor(() => expect(sent()).toEqual([{ items: [{ ...boss, sets }], groups: [] }]));
  });

  it("have random groups, with a line for each thing they can be", async () => {
    await open({ items: [], groups: [] });
    const add = contents().getByRole("button", { name: "New random group", hidden: true });
    await fireEvent.click(add);
    await waitFor(() => inspector().getByRole("textbox", { name: "Chance %" }));
    await type("Chance %", "60");
    await inspector().findByText("40% for nothing");
    await press("Add line");
    await press("Add position");
    await waitFor(() => expect(sent()).toHaveLength(4));
    const lines = [
      { percent: 60, ids: ["", ""] },
      { percent: 40, ids: ["", ""] },
    ];
    const group = { number: 0, name: "Random Group 1", positions: ["unit", "unit"], lines };
    expect(sent().at(-1)).toEqual({ items: [], groups: [group] });
  });

  it("send no item whose type is not picked yet, which waits on", async () => {
    const claws = { id: "ratf", percent: 100 };
    await open({ items: [{ ...boss, sets: [{ items: [claws] }] }], groups: [] });
    await fireEvent.click(contents().getByRole("treeitem", { name: "Boss" }));
    await press("Add type");
    const chances = () => inspector().getAllByRole("textbox", { name: "Chance %" });
    const [first] = chances() as [HTMLInputElement];
    await fireEvent.input(first, { target: { value: "60" } });
    await fireEvent.blur(first);
    const sets = [{ items: [{ ...claws, percent: 60 }] }];
    await waitFor(() => expect(sent()).toEqual([{ items: [{ ...boss, sets }], groups: [] }]));
    expect(chances()).toHaveLength(2);
  });

  it("lose a position by its place, so that what is picked from the others goes on", async () => {
    const lines = [{ percent: 100, ids: ["hfoo", "Hpal"] }];
    const group = { number: 3, name: "Camp", positions: ["unit" as const, "unit" as const], lines };
    await open({ items: [], groups: [group] });
    await fireEvent.click(contents().getByRole("treeitem", { name: "Camp" }));
    const [first] = inspector().getAllByRole("button", { name: "Take out" });
    await fireEvent.click(first as HTMLElement, { detail: 1 });
    // The second click of a double click, which the next position is under by then.
    await fireEvent.click(first as HTMLElement, { detail: 2 });
    expect(desk.sent).toEqual([["removePosition", { group: 3, position: 0 }]]);
    // It shows so before the core has answered, and the next change starts from it.
    expect(desk.editor.tables.randomGroup?.lines[0]?.ids).toEqual(["Hpal"]);
  });

  it("have a name in every list", async () => {
    await open({ items: [boss], groups: [] });
    await fireEvent.click(contents().getByRole("treeitem", { name: "Boss" }));
    await type("Name", "");
    await waitFor(() => expect(desk.editor.offers.tables.get({})?.items[0]?.name).toBe(""));
    contents().getByRole("treeitem", { name: "5" });
    desk.editor.contents.filter = "5";
    flushSync();
    contents().getByRole("treeitem", { name: "5" });
    desk.editor.chosen.choose([1]);
    flushSync();
    await waitFor(() => list("Type"));
    expect(await optionsOf("Type")).toEqual(["Nothing", "5", "Custom sets"]);
  });

  it("say why one was refused at that one alone, and nothing of it in another map", async () => {
    const other = { number: 5, name: "Camp", sets: [] };
    let answer = () => refused("noType", "There is no such item.");
    desk = await openTerrain({
      answers: {
        "terrain.tables": () => answered({ items: [boss, other], groups: [] }),
        "terrain.setTables": () => answer(),
      },
    });
    showAreas(desk);
    await waitFor(() => expect(desk.editor.tables.now).not.toBeNull());
    flushSync();
    const { tables, picks } = desk.editor;
    picks.table({ kind: "itemTable", number: 4 });
    expect(await tables.setTable({ name: "Bosses" })).toBe(false);
    expect(tables.refused).toBe("There is no such item.");
    picks.table({ kind: "itemTable", number: 5 });
    expect(tables.refused).toBe("");
    picks.table({ kind: "itemTable", number: 4 });
    expect(tables.refused).toBe("There is no such item.");

    // One that is refused once another map is open says nothing there.
    answer = () => {
      desk.openAnother();
      return refused("noType", "There is no such item.");
    };
    await tables.setTable({ name: "Bosses" });
    picks.table({ kind: "itemTable", number: 4 });
    expect(tables.refused).toBe("");
  });

  it("are taken away with Delete, and are no longer chosen", async () => {
    await open({ items: [boss], groups: [] });
    await fireEvent.click(contents().getByRole("treeitem", { name: "Boss" }));
    inspector().getByRole("heading", { name: "Item table" });
    desk.editor.remove();
    await waitFor(() => expect(sent()).toEqual([{ items: [], groups: [] }]));
    await waitFor(() =>
      expect(inspector().queryByRole("heading", { name: "Item table" })).toBeNull(),
    );
  });
});
