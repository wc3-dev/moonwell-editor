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
      return kind && { kind, entry: entryOf(id, name) };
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
      { kind: "ability", id: "Aatk", name: "Attack", fields: ["Abilities", "Hero Abilities"] },
      // One the lists do not have is of the first kind it can be.
      { kind: "ability", id: "AInv", name: "", fields: ["Abilities", "Hero Abilities"] },
      { kind: "ability", id: "AHhb", name: "Holy Light", fields: ["Hero Abilities"] },
      { kind: "upgrade", id: "Rhme", name: "Iron Forged Swords", fields: ["Requires"] },
      { kind: "unit", id: "hkee", name: "", fields: ["Requires"] },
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

  it("has a destructable's own texture", () => {
    const tree = [model("bfil", "Tree.mdl"), fieldOf({ id: "btxf", value: "Bark.blp" })];
    expect(modelOf(unitOf(tree))).toEqual({ path: "Tree.mdl", texture: "Bark.blp" });
  });
});
