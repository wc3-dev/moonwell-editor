import { describe, expect, it } from "vitest";
import { connect, type RandomPick, type ThingProperties } from "../../bridge/index.ts";
import { answered, FakeCore } from "../../bridge/testing.ts";
import { footman } from "../../mapView/testing.ts";
import { Properties, shownOf } from "./properties.svelte.ts";
import { propertiesOf } from "./testing.ts";

function open(given: Partial<ThingProperties> = {}, things = [footman(), footman({ number: 2 })]) {
  const core = new FakeCore(() => answered());
  connect(core);
  return { core, properties: new Properties(things, () => propertiesOf(given)) };
}

/** Any of a level, or of all levels for -1. */
const anyOf = (level: number): RandomPick => ({
  from: "any",
  level,
  class: 8,
  group: 0,
  position: 0,
  list: [],
});

describe("the properties of what is chosen", () => {
  it("are the first one's, and only what is changed goes to all", async () => {
    const { core, properties } = open({ health: 50, mana: 10 });
    expect([properties.several, properties.changed]).toEqual([true, false]);
    properties.set({ health: 80 });
    properties.set({ facing: 90 });
    expect(properties.now).toMatchObject({ health: 80, mana: 10, facing: 90 });
    await properties.send();
    expect(core.asked).toEqual([
      {
        command: "terrain.setProperties",
        args: { numbers: [1, 2], values: { health: 80, facing: 90 } },
      },
    ]);
  });

  it("are a start location's only when nothing else is chosen", () => {
    const start = footman({ number: 7, kind: "startLocation" });
    expect(shownOf([start, footman({ number: 8 }), footman()])?.number).toBe(8);
    expect(shownOf([start])).toBe(start);
    expect(shownOf([])).toBeUndefined();
  });

  it("are those that its kind has", () => {
    const has = (given: Partial<ThingProperties>) => {
      const { isDoodad, isUnit, isHero, canDrop } = open(given).properties;
      return Object.entries({ isDoodad, isUnit, isHero, canDrop })
        .filter(([, has]) => has)
        .map(([name]) => name);
    };
    const random = anyOf(-1);
    expect(has({ kind: "unit", typeId: "hfoo" })).toEqual(["isUnit", "canDrop"]);
    expect(has({ kind: "unit", typeId: "Hpal" })).toEqual(["isUnit", "isHero", "canDrop"]);
    expect(has({ kind: "unit", typeId: "uDNR", random })).toEqual(["canDrop"]);
    expect(has({ kind: "destructable" })).toEqual(["isDoodad", "canDrop"]);
    expect(has({ kind: "doodad" })).toEqual(["isDoodad"]);
    expect(has({ kind: "item" })).toEqual([]);
  });

  it("have an item in a slot, in the slots' order", () => {
    const { properties } = open({ items: [{ slot: 2, id: "ratf" }] });
    properties.setItem(4, "pghe");
    properties.setItem(0, "ratc");
    properties.setItem(2, "");
    expect(properties.now?.items).toEqual([
      { slot: 0, id: "ratc" },
      { slot: 4, id: "pghe" },
    ]);
  });

  it("change one ability, and a part of what is picked by chance", () => {
    const abilities = [
      { id: "AHbz", autocast: false, level: 1 },
      { id: "AHwe", autocast: false, level: 1 },
    ];
    const random = anyOf(3);
    const { properties } = open({ abilities, random });
    properties.setAbility(1, { level: 3 });
    properties.setRandom({ class: 2 });
    expect(properties.now?.abilities).toEqual([
      abilities[0],
      { id: "AHwe", autocast: false, level: 3 },
    ]);
    expect(properties.now?.random).toEqual({ ...random, class: 2 });
  });

  it("drop nothing, what a table has, or sets of its own", () => {
    const { properties } = open();
    expect(properties.dropping).toBe("none");
    properties.drop("own");
    expect(properties.dropping).toBe("own");
    expect(properties.now?.drops).toEqual([{ items: [{ id: "", percent: 100 }] }]);
    properties.drop(0);
    expect(properties.dropping).toBe(0);
    expect(properties.now?.drops).toEqual([]);
    properties.drop("none");
    expect([properties.dropping, properties.now?.dropTable]).toEqual(["none", -1]);
  });
});
