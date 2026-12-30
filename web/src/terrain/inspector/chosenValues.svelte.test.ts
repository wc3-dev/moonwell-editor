// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { RandomPick, SharedProperties, ThingProperties } from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { footman } from "../../mapView/testing.ts";
import { type Desk, openTerrain } from "../desk.svelte.testing.ts";
import { ChosenValues } from "./chosenValues.svelte.ts";
import { sharedOf } from "./testing.ts";

let desk: Desk;
let stop = () => {};
afterEach(() => {
  stop();
  desk.stop();
  vi.unstubAllGlobals();
});

/** The values of two units, over a core that says these. */
async function open(
  given: Partial<ThingProperties> = {},
  more: Partial<SharedProperties> = {},
  set = () => answered(),
) {
  desk = await openTerrain({
    things: [footman(), footman({ number: 2 })],
    answers: {
      "terrain.properties": () => answered(sharedOf(given, more)),
      "terrain.setProperties": set,
    },
  });
  let values: ChosenValues | undefined;
  stop = $effect.root(() => {
    values = new ChosenValues(desk.editor, [1, 2]);
    // As the inspector does, which shows them.
    $effect(() => void values?.now);
  });
  flushSync();
  await vi.waitFor(() => expect(values?.now).not.toBeNull());
  return values as ChosenValues;
}
const sent = () => desk.sent.map(([name, args]) => [name, (args as { values: unknown }).values]);

/** Any of a level, or of all levels for -1. */
const anyOf = (level: number): RandomPick => ({
  from: "any",
  level,
  class: 8,
  group: 0,
  position: 0,
  list: [],
});

describe("the values of what is chosen", () => {
  it("go to all of them, each change at once", async () => {
    const values = await open({ health: 50, mana: 10 }, { differ: ["mana"] });
    expect([values.several, values.one("health"), values.one("mana")]).toEqual([true, 50, null]);
    const first = values.set({ health: 80 });
    void values.set({ mana: 30 });
    // They show before the core has answered, which still says the old ones here.
    expect([values.one("health"), values.one("mana")]).toEqual([80, 30]);
    await first;
    expect(desk.sent).toEqual([
      ["setProperties", { numbers: [1, 2], values: { health: 80 } }],
      ["setProperties", { numbers: [1, 2], values: { mana: 30 } }],
    ]);
    await vi.waitFor(() => expect(values.one("mana")).toBeNull());
    expect(values.one("health")).toBe(50);
  });

  it("are as they were when the core refuses a change, which says why at the value", async () => {
    const values = await open({ dropTable: 1 }, {}, () =>
      refused("noType", "There is no table 7."),
    );
    values.drop(7);
    expect(values.dropping).toBe(7);
    await vi.waitFor(() => expect(values.dropping).toBe(1));
    expect([values.refusal("drops"), values.refusal("health")]).toEqual([
      "There is no table 7.",
      "",
    ]);
  });

  it("have an item in a slot, in the slots' order", async () => {
    const values = await open({ items: [{ slot: 2, id: "ratf" }] });
    values.setItem(4, "pghe");
    values.setItem(0, "ratc");
    values.setItem(2, "");
    expect(sent().at(-1)).toEqual([
      "setProperties",
      {
        items: [
          { slot: 0, id: "ratc" },
          { slot: 4, id: "pghe" },
        ],
      },
    ]);
  });

  it("keep an ability that is not picked yet to themselves", async () => {
    const had = { id: "AHbz", autocast: false, level: 1 };
    const none = { id: "", autocast: false, level: 1 };
    const values = await open({ abilities: [had] });
    values.setAbilities([had, none]);
    expect([values.now?.abilities, sent()]).toEqual([[had, none], []]);
    values.setAbility(0, { level: 3 });
    expect(values.now?.abilities).toEqual([{ ...had, level: 3 }, none]);
    values.setAbility(1, { id: "AHwe" });
    expect(sent()).toEqual([
      ["setProperties", { abilities: [{ ...had, level: 3 }] }],
      [
        "setProperties",
        {
          abilities: [
            { ...had, level: 3 },
            { ...none, id: "AHwe" },
          ],
        },
      ],
    ]);
  });

  it("keep an ability that is not picked yet beside one whose level the core lowers", async () => {
    const had = { id: "AHbz", autocast: false, level: 1 };
    const none = { id: "", autocast: false, level: 2 };
    const given = { abilities: [had] };
    const values = await open(given, {}, () => {
      // It has three levels.
      given.abilities = [{ ...had, level: 3 }];
      void desk.changed({});
      return answered();
    });
    values.setAbilities([none, had]);
    values.setAbility(1, { level: 10 });
    expect(values.now?.abilities).toEqual([none, { ...had, level: 10 }]);
    await vi.waitFor(() => expect(values.now?.abilities).toEqual([none, { ...had, level: 3 }]));
    flushSync();
    expect(values.now?.abilities).toEqual([none, { ...had, level: 3 }]);
    // An undo takes its place still.
    given.abilities = [had];
    await desk.changed({});
    await desk.editor.offers.properties.caughtUp({ numbers: [1, 2] });
    flushSync();
    expect(values.now?.abilities).toEqual([had]);
  });

  it("change a part of what is picked by chance, and wait for the first type of a list", async () => {
    const random = anyOf(3);
    const values = await open({ random });
    values.setRandom({ class: 2 });
    values.setRandom({ from: "list" });
    expect(values.now?.random).toEqual({ ...random, class: 2, from: "list" });
    const list = [{ id: "ratf", percent: 100 }];
    values.setRandom({ list });
    expect(sent()).toEqual([
      ["setProperties", { random: { ...random, class: 2 } }],
      ["setProperties", { random: { ...random, class: 2, from: "list", list } }],
    ]);
  });

  it("keep what is picked by chance and has no type yet to themselves", async () => {
    const claws = { id: "ratf", percent: 100 };
    const none = { id: "", percent: 0 };
    const random: RandomPick = { ...anyOf(-1), from: "list", list: [claws] };
    const values = await open({ random, drops: [{ items: [claws] }], dropTable: -1 });
    values.wait({ random: { ...random, list: [claws, none] } });
    const less = { ...claws, percent: 40 };
    values.setRandom({ list: [less, none] });
    expect(sent()).toEqual([["setProperties", { random: { ...random, list: [less] } }]]);
    expect(values.now?.random?.list).toEqual([less, none]);
    // The one that waits is changed alone, which is nothing to send.
    values.setRandom({ list: [less, { ...none, percent: 60 }] });
    expect(sent()).toHaveLength(1);

    const drops = [{ items: [less, none] }, { items: [none] }];
    void values.set({ drops });
    expect(sent().at(-1)).toEqual(["setProperties", { drops: [{ items: [less] }] }]);
    expect(values.now?.drops).toEqual(drops);
  });

  it("keep the chances of nothing that the map's own file has", async () => {
    const own = [
      { id: "ratf", percent: 50 },
      { id: "", percent: 50 },
    ];
    const values = await open({ drops: [{ items: own }], dropTable: -1 });
    const drops = [{ items: own.map((each) => ({ ...each, percent: 40 })) }];
    void values.set({ drops });
    expect(sent()).toEqual([["setProperties", { drops }]]);
  });

  it("show what an undo gives back while an ability waits for its type", async () => {
    const had = { id: "AHbz", autocast: false, level: 3 };
    const none = { id: "", autocast: false, level: 1 };
    const given = { abilities: [had] };
    const values = await open(given);
    values.setAbilities([had, none]);
    const change = async (abilities: (typeof had)[]) => {
      given.abilities = abilities;
      await desk.changed({});
      await desk.editor.offers.properties.caughtUp({ numbers: [1, 2] });
      flushSync();
    };
    await change([had]);
    expect(values.now?.abilities).toEqual([had, none]);
    await change([{ ...had, level: 1 }]); // Ctrl+Z takes back that it was given level 3
    expect(values.now?.abilities).toEqual([{ ...had, level: 1 }]);
    await change([had]); // Ctrl+Y
    expect(values.now?.abilities).toEqual([had]);
  });

  it("show what an undo gives back when a list is no longer what one is picked from", async () => {
    const list = [{ id: "hfoo", percent: 50 }];
    const given: Partial<ThingProperties> = { random: { ...anyOf(-1), from: "list", list } };
    const values = await open(given, { has: ["random"] });
    values.wait({
      random: { ...anyOf(-1), from: "list", list: [...list, { id: "", percent: 50 }] },
    });
    values.setRandom({ from: "any" });
    values.setRandom({ level: 5 });
    given.random = anyOf(-1); // Ctrl+Z takes back the level
    await desk.changed({});
    await desk.editor.offers.properties.caughtUp({ numbers: [1, 2] });
    flushSync();
    expect(values.now?.random?.level).toBe(-1);
  });

  it("keep a line that waits when the core has taken the others, and also when it refuses them", async () => {
    const claws = { id: "ratf", percent: 100 };
    const none = { id: "", percent: 0 };
    // A thing whose list was not what it is picked from has a level still.
    const given: Partial<ThingProperties> = { random: anyOf(3) };
    let refuses = false;
    const values = await open(given, { has: ["random"] }, () => {
      if (refuses) return refused("terrainFile", "The units cannot be written.");
      given.random = { ...anyOf(-1), from: "list", list: [claws] };
      void desk.changed({});
      return answered();
    });
    const random: RandomPick = { ...anyOf(3), from: "list", list: [claws, none] };
    await values.set({ random });
    flushSync();
    expect(values.now?.random?.list).toEqual([claws, none]);
    refuses = true;
    await values.set({ random: { ...random, list: [{ ...claws, percent: 40 }, none] } });
    flushSync();
    expect(values.now?.random?.list).toEqual([claws, none]);
  });

  it("say in the status bar why one was refused when they are off the page by then", async () => {
    const values = await open({}, {}, () => refused("terrainFile", "The units cannot be written."));
    const sent = values.set({ health: 50 });
    stop();
    await sent;
    expect(desk.said).toEqual(["The units cannot be written."]);
  });

  it("drop nothing, what a table has, or sets of their own, which wait for the first item", async () => {
    const values = await open();
    expect(values.dropping).toBe("none");
    values.drop("own");
    expect([values.dropping, sent()]).toEqual(["own", []]);
    void values.set({ health: 10 });
    expect([values.dropping, sent()]).toEqual(["own", [["setProperties", { health: 10 }]]]);
    const drops = [{ items: [{ id: "ratf", percent: 100 }] }];
    void values.set({ drops });
    expect(sent().at(-1)).toEqual(["setProperties", { dropTable: -1, drops }]);
    values.drop(0);
    expect([values.dropping, values.now?.drops]).toEqual([0, []]);
    values.drop("none");
    expect([values.dropping, values.now?.dropTable]).toEqual(["none", -1]);
  });
});
