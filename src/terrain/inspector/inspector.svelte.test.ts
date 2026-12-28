// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { MapTables, SharedProperties, ThingProperties } from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { entryOf } from "../../lists/testing.ts";
import { footman, regionMark } from "../../mapView/testing.ts";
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
    inspector().getByText("2 things chosen");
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
    await press("Add a type");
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
    await press("Add an ability");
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

  it("have a mine's gold, also that of a type made from it", async () => {
    const objects = { unit: [entryOf("n000", "Rich Mine", { baseId: "ngol" })] };
    const things = [footman({ typeId: "n000" })];
    await show({ typeId: "n000", gold: 9000 }, [1], { objects, things });
    await waitFor(() => expect(box("Gold").value).toBe("9000"));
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
  await press("Show in the Object Editor");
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
    await press("Add a set");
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
    await waitFor(() => inspector().getByRole("textbox", { name: "Chance in percent" }));
    await type("Chance in percent", "60");
    await inspector().findByText("40% for nothing");
    await press("Add a line");
    await press("Add a position");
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
    await press("Add a type");
    const chances = () => inspector().getAllByRole("textbox", { name: "Chance in percent" });
    const [first] = chances() as [HTMLInputElement];
    await fireEvent.input(first, { target: { value: "60" } });
    await fireEvent.blur(first);
    const sets = [{ items: [{ ...claws, percent: 60 }] }];
    await waitFor(() => expect(sent()).toEqual([{ items: [{ ...boss, sets }], groups: [] }]));
    expect(chances()).toHaveLength(2);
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
