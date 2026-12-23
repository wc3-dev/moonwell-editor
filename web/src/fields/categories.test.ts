import { describe, expect, it } from "vitest";
import type { FieldView } from "../bridge/index.ts";
import { categoriesOf, inMode } from "./categories.ts";
import { fieldOf } from "./testing.ts";

const shape = (fields: FieldView[]) =>
  categoriesOf(fields).map(({ key, name, fields }) => [key, name, fields.map((field) => field.id)]);

describe("an object's fields", () => {
  it("are in the editor's order of categories, with any other after them by name", () => {
    const fields = ["zeta", "", "data", "text", "alpha", "stats", "abil"].map((category) =>
      fieldOf({ id: `f_${category}`, category }),
    );

    expect(shape(fields)).toEqual([
      ["stats", "Stats", ["f_stats"]],
      ["abil", "Abilities", ["f_abil"]],
      ["text", "Text", ["f_text"]],
      ["data", "Data", ["f_data"]],
      ["", "Other", ["f_"]],
      ["alpha", "Alpha", ["f_alpha"]],
      ["zeta", "Zeta", ["f_zeta"]],
    ]);
  });

  it("are in World Editor's order in each, those without a sort key last and as they came", () => {
    const fields = [
      fieldOf({ id: "none" }),
      fieldOf({ id: "late", sort: "b20" }),
      fieldOf({ id: "also" }),
      fieldOf({ id: "early", sort: "a10" }),
      fieldOf({ id: "same", sort: "a10" }),
    ];

    expect(shape(fields)).toEqual([["stats", "Stats", ["early", "same", "late", "none", "also"]]]);
  });
});

describe("a field whose standard value the graphics modes have their own of", () => {
  const icon = fieldOf({
    id: "uico",
    value: "BTNPriest.blp",
    base: "BTNPriest.blp",
    modes: { de: "BTNPriestV1.blp" },
  });

  it("shows the mode's", () => {
    expect(inMode(icon)).toMatchObject({ value: "BTNPriestV1.blp", base: "BTNPriestV1.blp" });
  });

  it("shows the map's when the map changes it", () => {
    const changed = { ...icon, value: "BTNOwn.blp", changed: true };
    expect(inMode(changed)).toMatchObject({ value: "BTNOwn.blp", base: "BTNPriestV1.blp" });
  });

  it("is itself where the modes agree", () => {
    const life = fieldOf({ id: "uhpm", value: "420" });
    expect(inMode(life)).toBe(life);
    expect(inMode({ ...icon, modes: { sd: "BTNPriest.blp" } }).value).toBe("BTNPriest.blp");
  });
});
