import { describe, expect, it } from "vitest";
import { fieldOf, unitOf } from "../fields/testing.ts";
import { type Placeholder, placeholderOf } from "./placeholders.ts";
import { abilitiesOf, numberAt, sourceOf, valueNamed } from "./source.ts";

const footman = unitOf(
  [
    fieldOf({ id: "uhpm", value: "420" }),
    fieldOf({ id: "uhpr", value: "0.25" }),
    fieldOf({ id: "ua1b", value: "11" }),
    fieldOf({ id: "ua1d", value: "1" }),
    fieldOf({ id: "ua1s", value: "2" }),
    fieldOf({ id: "ua2b", value: "16" }),
    fieldOf({ id: "ua2d", value: "2" }),
    fieldOf({ id: "ua2s", value: "4" }),
  ],
  { id: "h000", baseId: "hfoo" },
);
const holyLight = unitOf(
  [
    fieldOf({ id: "anam", type: "string", value: "Holy Light" }),
    fieldOf({ id: "acas", level: 1, value: "3" }),
    fieldOf({ id: "acdn", level: 1, value: "5.5" }),
    fieldOf({ id: "acdn", level: 2, value: "4" }),
    fieldOf({ id: "Hhb1", label: "Amount Healed", data: 1, level: 1, value: "200" }),
    fieldOf({ id: "Hhb1", label: "Amount Healed", data: 1, level: 2, value: "400" }),
    fieldOf({ id: "atar", level: 1, value: "ground" }),
  ],
  { kind: "ability", id: "AHhb", levels: 2 },
);

const placeholder = (code: string) => placeholderOf(code) as Placeholder;

describe("what a text can name of an object", () => {
  it("is a unit's life, regeneration and the damage of its attacks", () => {
    const source = sourceOf(footman);
    expect(source.ids).toEqual(["h000", "hfoo"]);
    expect(source.values.map(({ key, leveled }) => [key, leveled])).toEqual([
      ["realHP", false],
      ["regenHP", false],
      ["mindmg1", false],
      ["maxdmg1", false],
      ["mindmg2", false],
      ["maxdmg2", false],
    ]);
    expect(source.values.map(({ key }) => numberAt(source, key, 0))).toEqual([
      "420",
      "0.25",
      "12",
      "13",
      "18",
      "24",
    ]);
  });

  it("is an item's charges, and nothing whose fields it lacks", () => {
    const item = unitOf([fieldOf({ id: "iuse", value: "3" })], { kind: "item", id: "stwp" });
    expect(sourceOf(item).values.map(({ key }) => key)).toEqual(["uses"]);
    const { values } = sourceOf(unitOf([fieldOf({ id: "uhpm", value: "420" })]));
    expect(values.map(({ key }) => key)).toEqual(["realHP"]);
  });

  it("is an ability's values at each level, its data by letter and with the field's name", () => {
    const source = sourceOf(holyLight, "Holy Light");
    expect(source.values).toEqual([
      { key: "Cast", name: "Casting Time", leveled: true },
      { key: "Cool", name: "Cooldown", leveled: true },
      { key: "DataA", name: "Amount Healed", leveled: true },
    ]);
    expect([numberAt(source, "Cool", 2), numberAt(source, "dataa", 1)]).toEqual(["4", "200"]);
    expect(numberAt(source, "Cool", 3)).toBeUndefined();
  });

  it("is an ability's data past the ninth too", () => {
    const cleave = unitOf(
      [9, 10, 14].map((data) =>
        fieldOf({ id: `Cl${data}`, label: "", data, level: 1, value: "1" }),
      ),
      { kind: "ability", id: "AUs3", levels: 1 },
    );
    expect(sourceOf(cleave).values.map(({ key }) => key)).toEqual(["DataI", "DataJ", "DataN"]);
    expect(numberAt(sourceOf(cleave), "DataJ", 1)).toBe("1");
  });

  it("is a number of the game's table that is none of an ability's fields, which is not offered", () => {
    const incinerate = unitOf([fieldOf({ id: "acdn", level: 1, value: "20" })], {
      kind: "ability",
      id: "ANia",
      levels: 1,
      otherNumbers: { DataA1: "2", Cool1: "3" },
    });
    const source = sourceOf(incinerate);
    expect([numberAt(source, "DataA", 1), numberAt(source, "Cool", 1)]).toEqual(["2", "20"]);
    expect(source.values.map(({ key }) => key)).toEqual(["Cool"]);
  });

  it("is a field that only a few abilities have in the place of the duration", () => {
    const field = fieldOf({ id: "mcdr", label: "Duration - Normal", level: 1, value: "60" });
    const source = sourceOf(unitOf([field], { kind: "ability", id: "AHmc", levels: 1 }));
    expect(source.values).toEqual([{ key: "Dur", name: "Duration - Normal", leveled: true }]);
    expect(numberAt(source, "Dur", 1)).toBe("60");
  });

  it("is what the effects of an upgrade start with and add, with the field's name", () => {
    const upgrade = unitOf(
      [
        fieldOf({ id: "gba1", label: "Effect 1 - Hit Point Bonus - Base", value: "100" }),
        fieldOf({ id: "gba2", label: "Effect 2 - Attack Speed Bonus - Base", value: "0.2" }),
        fieldOf({ id: "gmo2", label: "Effect 2 - Attack Speed Bonus - Increment", value: "0.1" }),
      ],
      { kind: "upgrade", id: "Rhan" },
    );
    const source = sourceOf(upgrade);
    expect(source.values).toEqual([
      { key: "base1", name: "Effect 1 - Hit Point Bonus - Base", leveled: false },
      { key: "base2", name: "Effect 2 - Attack Speed Bonus - Base", leveled: false },
      { key: "mod2", name: "Effect 2 - Attack Speed Bonus - Increment", leveled: false },
    ]);
    expect(source.values.map(({ key }) => numberAt(source, key, 0))).toEqual(["100", "0.2", "0.1"]);
    expect(valueNamed(source, placeholder("<Rhan,base2,%>"))?.value.key).toBe("base2");
    expect(numberAt(source, "base", 1)).toBe("100");
  });

  it("is nothing of a buff", () => {
    expect(sourceOf(unitOf([fieldOf({ id: "ftip" })], { kind: "buff" })).values).toEqual([]);
  });
});

describe("a placeholder's value", () => {
  it("is found in any case, with its level or with the number its key ends in", () => {
    const [unit, ability] = [sourceOf(footman), sourceOf(holyLight)];
    const named = (source: typeof unit, code: string) => {
      const found = valueNamed(source, placeholder(code));
      return found && [found.value.key, found.level];
    };
    expect(named(ability, "<AHhb,dataa2>")).toEqual(["DataA", 2]);
    expect(named(unit, "<h000,MinDmg1>")).toEqual(["mindmg1", 0]);
    expect(named(unit, "<h000,realhp>")).toEqual(["realHP", 0]);
    expect(named(unit, "<h000,Dur1>")).toBeUndefined();
  });
});

it("the abilities listed are those of every list of abilities, each once", () => {
  const list = (id: string, value: string, listOf: "ability" | "upgrade" = "ability") =>
    fieldOf({ id, type: "objectList", listOf, value });
  expect(
    abilitiesOf(
      unitOf([
        list("uabi", "Adef,Aatk"),
        list("uhab", "AHhb,Adef"),
        list("upgr", "Rhme", "upgrade"),
      ]),
    ),
  ).toEqual(["Adef", "Aatk", "AHhb"]);
});
