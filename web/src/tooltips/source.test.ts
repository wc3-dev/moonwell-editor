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
  ],
  { id: "h000", baseId: "hfoo" },
);
const holyLight = unitOf(
  [
    fieldOf({ id: "anam", type: "string", value: "Holy Light" }),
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
  it("is a unit's life, regeneration and the damage of its first attack", () => {
    const source = sourceOf(footman);
    expect(source.ids).toEqual(["h000", "hfoo"]);
    expect(source.values.map(({ key, leveled }) => [key, leveled])).toEqual([
      ["realHP", false],
      ["regenHP", false],
      ["mindmg1", false],
      ["maxdmg1", false],
    ]);
    expect(source.values.map(({ key }) => numberAt(source, key, 0))).toEqual([
      "420",
      "0.25",
      "12",
      "13",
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
      { key: "Cool", name: "Cooldown", leveled: true },
      { key: "DataA", name: "Amount Healed", leveled: true },
    ]);
    expect([numberAt(source, "Cool", 2), numberAt(source, "dataa", 1)]).toEqual(["4", "200"]);
    expect(numberAt(source, "Cool", 3)).toBeUndefined();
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
