import { describe, expect, it } from "vitest";
import type { FieldView } from "../bridge/index.ts";
import {
  blocksOf,
  buttonOf,
  type Category,
  categoriesOf,
  countOf,
  favouritesOf,
  hasLines,
  holds,
  inMode,
  isChanged,
  kept,
} from "./rows.ts";
import { fieldOf } from "./testing.ts";

const shape = (categories: Category[]) =>
  categories.map(({ key, rows }) => [key, rows.map(({ id }) => id)]);

const life = fieldOf({ id: "uhpm", label: "Hit Points (Base)", value: "650", changed: true });
const regeneration = fieldOf({ id: "uhpr", label: "Hit Points Regeneration", value: "0.25" });
const speed = fieldOf({ id: "umvs", label: "Movement Speed", category: "move", value: "270" });
const name = fieldOf({ id: "unam", label: "Name", category: "text", value: "Footman" });
const unit = [life, regeneration, speed, name];

const healed = [1, 2, 3].map((level) =>
  fieldOf({
    id: "Hhb1",
    label: "Amount Healed",
    category: "data",
    level,
    value: String(100 * level),
    changed: level === 2,
  }),
);
const cooldown = [2, 1].map((level) => fieldOf({ id: "acdn", label: "Cooldown", level }));
const levels = fieldOf({ id: "alev", label: "Levels", category: "data", value: "3" });

const attack = [
  fieldOf({ id: "ua1c", label: "Attack 1 - Cooldown", sort: "a" }),
  fieldOf({ id: "ua1b", label: "Attack 1 - Damage Base", sort: "b", value: "11" }),
  fieldOf({ id: "ua1d", label: "Attack 1 - Damage Number of Dice", sort: "c", value: "1" }),
  fieldOf({ id: "ua1s", label: "Attack 1 - Damage Sides", sort: "d", value: "2", changed: true }),
];

describe("an object's categories", () => {
  it("are in the editor's order, with any other after them by name", () => {
    const fields = ["zeta", "", "data", "text", "alpha", "stats", "abil"].map((category) =>
      fieldOf({ id: `f_${category}`, category }),
    );
    expect(categoriesOf(fields).map(({ key, name }) => [key, name])).toEqual([
      ["stats", "Stats"],
      ["abil", "Abilities"],
      ["text", "Text"],
      ["data", "Data"],
      ["", "Other"],
      ["alpha", "Alpha"],
      ["zeta", "Zeta"],
    ]);
  });

  it("have World Editor's order in each, fields without a sort key last and as they came", () => {
    const fields = [
      fieldOf({ id: "none" }),
      fieldOf({ id: "late", sort: "b20" }),
      fieldOf({ id: "also" }),
      fieldOf({ id: "early", sort: "a10" }),
      fieldOf({ id: "same", sort: "a10" }),
    ];
    expect(shape(categoriesOf(fields))).toEqual([
      ["stats", ["early", "same", "late", "none", "also"]],
    ]);
  });

  it("have one row for a field of each level, with its levels in order", () => {
    const categories = categoriesOf([...healed, ...cooldown, levels]);
    expect(shape(categories)).toEqual([
      ["stats", ["acdn"]],
      ["data", ["Hhb1", "alev"]],
    ]);
    const rows = categories.flatMap(({ rows }) => rows);
    expect(rows.map((row) => row.levels)).toEqual([true, true, false]);
    expect(rows[0]?.items).toEqual([cooldown[1], cooldown[0]]);
    expect(rows[1]?.items).toEqual(healed);
  });

  it("have one row for a total of dice, where its base would be", () => {
    const [category] = categoriesOf(attack);
    expect(category?.rows.map(({ id, label }) => [id, label])).toEqual([
      ["ua1c", "Attack 1 - Cooldown"],
      ["ua1b", "Attack 1 - Damage"],
    ]);
    expect(category?.rows[1]?.items.map(isChanged)).toEqual([true]);
  });

  it("can be left with only some rows, and none without any", () => {
    const changed = kept(categoriesOf([...unit, ...healed]), ({ items }) => items.some(isChanged));
    expect(shape(changed)).toEqual([
      ["stats", ["uhpm"]],
      ["data", ["Hhb1"]],
    ]);
    // Every level still shows.
    expect(changed[1]?.rows[0]?.items).toHaveLength(3);
  });

  it("count each field once, whatever its levels, and all of a total", () => {
    const rows = categoriesOf([...attack, ...healed]).flatMap(({ rows }) => rows);
    expect(countOf(rows)).toBe(5);
    expect(countOf(rows, ({ changed }) => changed)).toBe(2);
  });
});

describe("the filter", () => {
  const says = ({ id, value }: FieldView) => (id === "umvs" ? "Average (270)" : value);
  const find = (text: string, fields: FieldView[] = unit) =>
    kept(categoriesOf(fields), (row) => holds(row, text, says)).flatMap(({ rows }) =>
      rows.map(({ id }) => id),
    );

  it("goes by the name, the id and the value, as it is or as it shows, whatever the case", () => {
    expect(find("hit POI")).toEqual(["uhpm", "uhpr"]);
    expect(find("UMVS")).toEqual(["umvs"]);
    expect(find("foot")).toEqual(["unam"]);
    expect(find("average")).toEqual(["umvs"]);
    expect(find("no such field")).toEqual([]);
    expect(find("  ")).toHaveLength(4);
  });

  it("goes by the value at any level, and by any field of a total", () => {
    expect(find("300", [...healed, levels])).toEqual(["Hhb1"]);
    expect(find("ua1s", attack)).toEqual(["ua1b"]);
    expect(find("number of dice", attack)).toEqual(["ua1b"]);
  });
});

describe("the favourites", () => {
  it("are a category of their own, in the order the fields stand", () => {
    const favourites = favouritesOf(categoriesOf(unit), ["unam", "uhpr", "gone"]);
    expect(favourites && shape([favourites])).toEqual([["favourites", ["uhpr", "unam"]]]);
  });

  it("are none without any", () => {
    expect(favouritesOf(categoriesOf(unit), [])).toBeNull();
  });
});

describe("a field whose standard value the graphics modes have their own of", () => {
  const icon = fieldOf({
    id: "uico",
    value: "BTNPriest.blp",
    base: "BTNPriest.blp",
    fileNames: "Priest",
    baseFileNames: "Priest",
    modes: { de: { value: "BTNPriestV1.blp", fileNames: "Priest, Healer" } },
  });
  const shown = (field: FieldView) => inMode({ fields: [field] } as never).fields[0];

  it("shows the mode's, by World Editor's names for it", () => {
    expect(shown(icon)).toMatchObject({
      value: "BTNPriestV1.blp",
      base: "BTNPriestV1.blp",
      fileNames: "Priest, Healer",
      baseFileNames: "Priest, Healer",
    });
  });

  it("shows the map's when the map changes it", () => {
    const changed = { ...icon, value: "BTNOwn.blp", fileNames: null, changed: true };
    expect(shown(changed)).toMatchObject({
      value: "BTNOwn.blp",
      base: "BTNPriestV1.blp",
      fileNames: null,
      baseFileNames: "Priest, Healer",
    });
  });

  it("is itself where the modes agree", () => {
    expect(shown(life)).toBe(life);
    const others = { sd: { value: "BTNOld.blp", fileNames: null } };
    expect(shown({ ...icon, modes: others })?.value).toBe("BTNPriest.blp");
  });
});

describe("a button's place on the command card", () => {
  const x = fieldOf({ id: "abpx", label: "Button Position - Normal (X)" });
  const y = fieldOf({ id: "abpy", label: "Button Position - Normal (Y)" });
  const off = fieldOf({ id: "aubx", label: "Button Position - Turn Off (X)" });

  it("is found from its X or its Y", () => {
    expect(buttonOf(x, [x, y, off])).toEqual({ x, y });
    expect(buttonOf(y, [x, y, off])).toEqual({ x, y });
  });

  it("is found whatever the language of the game", () => {
    for (const button of ["ubp", "abp", "arp", "aub", "gbp"]) {
      const across = fieldOf({ id: `${button}x`, label: "Position du bouton (X)" });
      const down = fieldOf({ id: `${button}y`, label: "Position du bouton (Y)" });
      expect(buttonOf(down, [across, down])).toEqual({ x: across, y: down });
    }
  });

  it("is none for another field, or without the other half", () => {
    expect(buttonOf(life, [life, x, y])).toBeNull();
    expect(buttonOf(off, [x, y, off])).toBeNull();
  });
});

describe("the map's settings", () => {
  it("have their categories as they come, by the names they have", () => {
    const fields = [
      fieldOf({ id: "b", category: "Upkeep", sort: "z" }),
      fieldOf({ id: "a", category: "Armor" }),
      fieldOf({ id: "c", category: "Upkeep", sort: "y" }),
    ];
    expect(shape(categoriesOf(fields, true))).toEqual([
      ["Upkeep", ["c", "b"]],
      ["Armor", ["a"]],
    ]);
    expect(categoriesOf(fields, true).map(({ name }) => name)).toEqual(["Upkeep", "Armor"]);
  });

  it("are made in blocks where there are more than an object has", () => {
    const rowsOf = (count: number) =>
      categoriesOf(Array.from({ length: count }, (_, at) => fieldOf({ id: `f${at}` }))).flatMap(
        ({ rows }) => rows,
      );
    expect(blocksOf(rowsOf(100)).map(({ length }) => length)).toEqual([100]);
    expect(blocksOf(rowsOf(101)).map(({ length }) => length)).toEqual([40, 40, 21]);
    expect(blocksOf(rowsOf(101)).flat()).toEqual(rowsOf(101));
  });

  it("have a box of several lines where the core says so", () => {
    expect(hasLines(fieldOf({ id: "description", meta: "lines" }))).toBe(true);
    expect(hasLines(fieldOf({ id: "name" }))).toBe(false);
    expect(hasLines(fieldOf({ id: "utub" }))).toBe(true);
  });
});
