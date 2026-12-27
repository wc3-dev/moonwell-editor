import { describe, expect, it } from "vitest";
import type { Kind, ListOf } from "../bridge/index.ts";
import { fieldOf, unitOf } from "../fields/testing.ts";
import { entryOf } from "../lists/testing.ts";
import { modelOf } from "./model.ts";
import { usesOf } from "./uses.ts";

describe("what an object uses", () => {
  const known: Partial<Record<ListOf, [Kind, string, string][]>> = {
    ability: [
      ["ability", "Aatk", "Attack"],
      ["ability", "AHhb", "Holy Light"],
    ],
    object: [["upgrade", "Rhme", "Iron Forged Swords"]],
  };
  const lists = {
    findIn: (listOf: ListOf | null, id: string) => {
      const [kind, , name] = known[listOf ?? "unit"]?.find((each) => each[1] === id) ?? [];
      return (
        kind && { kind, entry: { ...entryOf(id, name), suffix: id === "AHhb" ? "(Neutral)" : "" } }
      );
    },
  };
  const list = (label: string, listOf: ListOf, value: string) =>
    fieldOf({ id: label, label, type: "objectList", listOf, value });

  it("is each object its fields name once, in their order, with the fields that name it", () => {
    const paladin = unitOf([
      list("Abilities", "ability", "Aatk,AInv"),
      fieldOf({ id: "uhpm", value: "100" }),
      list("Hero Abilities", "ability", "AHhb,AInv,Aatk"),
      list("Requires", "object", "Rhme,hkee"),
    ]);
    expect(usesOf(paladin, lists)).toEqual([
      {
        kind: "ability",
        id: "Aatk",
        name: "Attack",
        suffix: "",
        fields: ["Abilities", "Hero Abilities"],
      },
      // One the lists do not have is of the first kind it can be.
      {
        kind: "ability",
        id: "AInv",
        name: "",
        suffix: "",
        fields: ["Abilities", "Hero Abilities"],
      },
      {
        kind: "ability",
        id: "AHhb",
        name: "Holy Light",
        suffix: "(Neutral)",
        fields: ["Hero Abilities"],
      },
      { kind: "upgrade", id: "Rhme", name: "Iron Forged Swords", suffix: "", fields: ["Requires"] },
      { kind: "unit", id: "hkee", name: "", suffix: "", fields: ["Requires"] },
    ]);
  });
});

describe("the model that stands for an object", () => {
  const model = (id: string, value: string) =>
    fieldOf({ id, type: "string", asset: "model", value });

  it("is its own before its art, and the first of several", () => {
    const missile = model("ua1m", "Arrow.mdl");
    expect(modelOf(unitOf([missile, model("umdl", "Footman.mdl")]))?.path).toBe("Footman.mdl");
    expect(modelOf(unitOf([model("asat", "B.mdl"), model("atat", " A.mdl,C.mdl")]))?.path).toBe(
      "A.mdl",
    );
    expect(modelOf(unitOf([model("umdl", ""), missile]))?.path).toBe("Arrow.mdl");
    expect(modelOf(unitOf([model("umdl", " ")]))).toBeNull();
  });

  it("is the first of a doodad's or destructable's variations, which have a file each", () => {
    const pathOf = (model: string, path: string, count: string, variations: string) =>
      modelOf(
        unitOf([
          fieldOf({ id: model, type: "string", asset: "model", value: path }),
          fieldOf({ id: count, value: variations }),
        ]),
      )?.path;
    expect(pathOf("dfil", "Trash", "dvar", "4")).toBe("Trash0");
    expect(pathOf("bfil", "Tree.mdl", "bvar", "10")).toBe("Tree0.mdl");
    expect(pathOf("dfil", "Brazier.mdx", "dvar", "1")).toBe("Brazier.mdx");
  });

  it("is the one without a number where the mode has none for the first variation", () => {
    const rock = unitOf([model("dfil", "Rock.mdx"), fieldOf({ id: "dvar", value: "3" })]);
    expect(modelOf(rock)).toEqual({ path: "Rock0.mdx", instead: "Rock.mdx", texture: "" });
  });

  it("has a destructable's own texture", () => {
    const tree = [model("bfil", "Tree.mdl"), fieldOf({ id: "btxf", value: "Bark.blp" })];
    expect(modelOf(unitOf(tree))).toEqual({ path: "Tree.mdl", instead: "", texture: "Bark.blp" });
  });
});
