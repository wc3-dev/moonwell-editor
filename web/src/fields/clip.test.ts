import { describe, expect, it } from "vitest";
import type { FieldView } from "../bridge/index.ts";
import { fits, pasted } from "./clip.ts";
import { type Total, totalsOf } from "./dice.ts";
import { choicesOf, fieldOf } from "./testing.ts";

const field = (id: string, type: FieldView["type"], more: Partial<FieldView> = {}) =>
  fieldOf({ id, type, ...more });
const life = field("uhpm", "int", { value: "420" });
const armor = field("udef", "int", { value: "2" });
const cooldown = field("ua1c", "float", { value: "1.35" });
const name = field("unam", "string", { value: "Footman" });
const hostile = field("uhos", "bool", { value: "0" });
const attack = field("ua1t", "choice", { choice: "attackType", value: "normal" });
const abilities = field("uabi", "objectList", { listOf: "ability", value: "Aatk,AInv" });
const heroAbilities = field("uhab", "objectList", { listOf: "ability", value: "" });
const autocast = field("udaa", "objectRef", { listOf: "ability", value: "" });
const trains = field("utra", "objectList", { listOf: "unit", value: "hfoo" });
const requires = field("ureq", "objectList", { listOf: "object", value: "" });

const total = (base: string, dice: string, sides: string, prefix = "ua1"): Total => {
  const parts = { b: base, d: dice, s: sides };
  const fields = Object.entries(parts).map(([end, value]) => fieldOf({ id: prefix + end, value }));
  return totalsOf(fields)[0] as Total;
};

describe("a copied value", () => {
  it("goes into a field of its kind", () => {
    expect(fits(armor, life)).toBe(true);
    expect(fits(name, field("utip", "string"))).toBe(true);
    expect(fits(hostile, field("ubdg", "bool"))).toBe(true);
    expect(fits(abilities, heroAbilities)).toBe(true);
  });

  it("goes into any field of a number, where a whole one has to be whole", () => {
    expect(fits(armor, cooldown)).toBe(true);
    expect(fits(cooldown, life)).toBe(false);
    expect(fits({ ...cooldown, value: "3" }, life)).toBe(true);
  });

  it("goes only into a field with the same choices", () => {
    expect(fits(attack, { ...attack, id: "ua2t" })).toBe(true);
    expect(fits(attack, { ...attack, id: "udty", choice: "defenseType" })).toBe(false);
    expect(fits(name, field("ushu", "string", { choice: "shadowTexture" }))).toBe(false);
  });

  it("of objects goes where their kind does, and one of them where a field holds one", () => {
    expect(fits(trains, abilities)).toBe(false);
    expect(fits(trains, requires)).toBe(true);
    expect(fits(requires, trains)).toBe(false);
    expect(fits(abilities, autocast)).toBe(false);
    expect(fits({ ...abilities, value: "Aatk" }, autocast)).toBe(true);
    expect(fits(autocast, abilities)).toBe(true);
  });

  it("goes into no field of another kind", () => {
    expect(fits(name, life)).toBe(false);
    expect(fits(armor, name)).toBe(false);
    expect(fits(hostile, life)).toBe(false);
    expect(fits(abilities, name)).toBe(false);
  });

  it("is the value a field gets", () => {
    expect(pasted(armor, life)).toEqual([{ field: life, value: "2" }]);
  });

  it("is the 0 or False it shows where the data leave it out", () => {
    const mana = field("umpm", "int", { value: "" });
    const regeneration = field("umpr", "float", { value: "" });
    expect([fits(mana, life), fits(regeneration, life)]).toEqual([true, true]);
    expect(pasted(regeneration, cooldown)).toEqual([{ field: cooldown, value: "0" }]);
    expect(pasted(field("ubdg", "bool", { value: "" }), hostile)).toEqual([
      { field: hostile, value: "0" },
    ]);
    // A text and a list of objects can be empty.
    expect(pasted(autocast, abilities)).toEqual([{ field: abilities, value: "" }]);
  });

  it("is no choice where the data leave that out, which goes only where it is the standard", () => {
    const list = choicesOf({ normal: "Normal" });
    const none = { ...attack, value: "" };
    const other = { ...attack, base: "" };
    expect(fits(none, attack, list)).toBe(false);
    expect(fits(none, other, list)).toBe(true);
    expect(pasted(none, other, list)).toEqual([{ field: other, value: null }]);
  });

  it("of flags is without any where the data leave it out", () => {
    const flags = (store: "int" | "string") => choicesOf({ "1": "Air" }, { flags: true, store });
    const none = { ...attack, value: "" };
    expect(fits(none, attack, flags("int"))).toBe(true);
    expect(pasted(none, attack, flags("int"))).toEqual([{ field: attack, value: "0" }]);
    expect(pasted(none, attack, flags("string"))).toEqual([{ field: attack, value: "" }]);
  });
});

describe("a copied total of dice", () => {
  const [first, second] = [total("11", "1", "2"), total("1", "1", "1", "ua2")];

  it("goes into another total and into no field", () => {
    expect(fits(first, second)).toBe(true);
    expect(fits(first, life)).toBe(false);
    expect(fits(life, first)).toBe(false);
  });

  it("makes it roll the same range", () => {
    expect(pasted(first, second)).toEqual([
      { field: second.base, value: "11" },
      { field: second.sides, value: "2" },
    ]);
  });
});
