import { describe, expect, it } from "vitest";
import type { ChoiceList, FieldView } from "../bridge/index.ts";
import { entryOf as objectOf } from "../lists/testing.ts";
import { choicesOf, fieldOf } from "./testing.ts";
import { FieldValues, flagsOf, flagsValue, idsOf, numbersOf } from "./values.ts";

const attackType = choicesOf({ normal: "Normal", hero: "Hero" });
const targets = choicesOf(
  { air: "Air", ground: "Ground", enemies: "Enemy", invulnerable: "Invulnerable" },
  { flags: true },
);
const [, , enemies, invulnerable] = targets.entries;
if (enemies && invulnerable) {
  enemies.alternates = ["enemy"];
  invulnerable.alternates = ["invu"];
}
const bits = choicesOf(
  { "1": "Small", "2": "Medium", "4": "Large", "8": "Unlisted" },
  { flags: true, store: "int" },
);
if (bits.entries[3]) bits.entries[3].hidden = true;
const shadows = choicesOf({ "ShadowHouse.blp": "House" });

const choices: Record<string, ChoiceList> = {
  attackType,
  targetList: targets,
  defenseTypeBits: bits,
  shadowTexture: shadows,
};
const abilities = [
  objectOf("AHhb", "Holy Light"),
  objectOf("AHds", "Divine Shield"),
  objectOf("AInv", "Inventory", { suffix: "(Hero)" }),
];
const values = new FieldValues((name) => choices[name], {
  findIn: (listOf, id) => {
    const entry = listOf === "ability" ? abilities.find((each) => each.id === id) : undefined;
    return entry && { kind: "ability", entry };
  },
});
const says = (field: Partial<FieldView>) => values.textOf(fieldOf({ id: "f", ...field }));

describe("what a value says", () => {
  it("is World Editor's label for it, or the value where there is none", () => {
    const attack = { type: "choice", choice: "attackType" } as const;
    expect(says({ ...attack, value: "hero" })).toBe("Hero");
    expect(says({ ...attack, value: "magic" })).toBe("magic");
    expect(says({ ...attack, choice: "notLoaded", value: "hero" })).toBe("hero");
  });

  it("is the labels of a list, whichever way the data spells them", () => {
    const at = { type: "choice", choice: "targetList" } as const;
    expect(says({ ...at, value: "ground,air" })).toBe("Ground, Air");
    expect(says({ ...at, value: "air,invu,own" })).toBe("Air, Invulnerable, own");
  });

  it("is the labels of a number's bits, without those World Editor does not list", () => {
    const type = { type: "choice", choice: "defenseTypeBits" } as const;
    expect(says({ ...type, value: "5" })).toBe("Small, Large");
    expect(says({ ...type, value: "12" })).toBe("Large");
    expect(says({ ...type, value: "0" })).toBe("None");
    expect(says({ ...type, value: "8" })).toBe("None");
  });

  it("is the names of the objects it holds, or the id of one that is not there", () => {
    const list = { type: "objectList", listOf: "ability" } as const;
    expect(says({ ...list, value: "AHhb, AHds,A0zz" })).toBe("Holy Light, Divine Shield, A0zz");
    expect(says({ type: "objectRef", listOf: "ability", value: "AInv" })).toBe("Inventory (Hero)");
    // World Editor has no suffixes in a list of skins.
    expect(says({ ...list, meta: "abilitySkinList", value: "AHhb,AInv" })).toBe(
      "Holy Light, Inventory",
    );
  });

  it("is the names World Editor has for a file, or its label where it offers a list", () => {
    const shadow = {
      type: "string",
      choice: "shadowTexture",
      fileNames: "Farm, Barracks",
    } as const;
    expect(says({ ...shadow, value: "ShadowHouse.blp" })).toBe("House");
    expect(says({ ...shadow, value: "Other.blp" })).toBe("Farm, Barracks");
    expect(says({ type: "string", meta: "model", value: "A.mdl", fileNames: "Paladin" })).toBe(
      "Paladin",
    );
    expect(says({ type: "string", meta: "model", value: "A.mdl" })).toBe("A.mdl");
  });

  it("is True or False, a real number with three decimals, and any other as it is", () => {
    expect([says({ type: "bool", value: "1" }), says({ type: "bool", value: "0" })]).toEqual([
      "True",
      "False",
    ]);
    expect(says({ type: "float", value: "0.15" })).toBe("0.150");
    expect(says({ type: "float", value: "190" })).toBe("190.000");
    expect(says({ type: "int", value: "420" })).toBe("420");
  });

  it("is World Editor's word for nothing when it holds nothing", () => {
    const nothing: [Partial<FieldView>, string][] = [
      [{ type: "int" }, "0"],
      [{ type: "float" }, "0.000"],
      [{ type: "bool" }, "False"],
      [{ type: "choice", choice: "attackType" }, "None"],
      [{ type: "choice", choice: "targetList" }, ""],
      [{ type: "string", choice: "shadowTexture" }, "None"],
      [{ type: "string", meta: "model" }, "None"],
      [{ type: "string", meta: "soundLabel" }, "None"],
      [{ type: "string", meta: "orderString" }, "None"],
      [{ type: "string", meta: "modelList" }, ""],
      [{ type: "string", meta: "string" }, ""],
      [{ type: "objectList", listOf: "ability" }, ""],
    ];
    for (const [field, word] of nothing) {
      expect(says({ ...field, value: "" }), JSON.stringify(field)).toBe(word);
    }
  });

  it("can be asked of the standard value too", () => {
    const field = fieldOf({ id: "f", type: "float", value: "2", base: "1.5" });
    expect(values.standardOf(field)).toBe("1.500");
  });
});

describe("the editor of a field", () => {
  it("is by its type, and by the list of its values", () => {
    const editors: [Partial<FieldView>, string][] = [
      [{ type: "int" }, "number"],
      [{ type: "float" }, "number"],
      [{ type: "bool" }, "switch"],
      [{ type: "string" }, "text"],
      [{ type: "string", choice: "shadowTexture" }, "choice"],
      [{ type: "choice", choice: "attackType" }, "choice"],
      [{ type: "choice", choice: "targetList" }, "flags"],
      [{ type: "choice", choice: "defenseTypeBits" }, "flags"],
      [{ type: "choice", choice: "notLoaded" }, "text"],
      [{ type: "objectList", listOf: "ability" }, "objects"],
      [{ type: "objectRef", listOf: "object" }, "objects"],
      [{ type: "objectList", listOf: null }, "text"],
    ];
    for (const [field, editor] of editors) {
      expect(values.editorOf(fieldOf({ id: "f", ...field })), JSON.stringify(field)).toBe(editor);
    }
  });
});

describe("flags", () => {
  it("are read as their list spells them, and unknown ones as they are", () => {
    expect(flagsOf(targets, "Air, ENEMY,hostile")).toEqual(["air", "enemies", "hostile"]);
    expect(flagsOf(targets, "own,invu,own,invulnerable")).toEqual(["own", "invulnerable"]);
    expect(flagsOf(targets, "")).toEqual([]);
  });

  it("are written in the order of their list, with the unknown ones after", () => {
    expect(flagsValue(targets, ["hostile", "enemies", "air"])).toBe("air,enemies,hostile");
    expect(flagsValue(targets, [])).toBe("");
  });

  it("are the bits of a number, of which none is lost", () => {
    expect(flagsOf(bits, "6")).toEqual(["2", "4"]);
    expect(flagsValue(bits, ["4", "2"])).toBe("6");
    expect(flagsValue(bits, [])).toBe("0");
    // One that is hidden, and one the list does not know.
    expect(flagsOf(bits, "24")).toEqual(["8", "16"]);
    expect(flagsValue(bits, [...flagsOf(bits, "24"), "1"])).toBe("25");
    expect(flagsOf(bits, "-1")).toHaveLength(32);
    expect(flagsValue(bits, flagsOf(bits, "-1"))).toBe("-1");
  });
});

it("a list of ids has no empty ones", () => {
  expect(idsOf("AHhb, AHds,,AInv ")).toEqual(["AHhb", "AHds", "AInv"]);
});

describe("the values of the map's settings", () => {
  const armor = { type: "string", choice: "defenseTypes", meta: "defenseTable" } as const;
  const music = { type: "string", choice: "musicFiles", meta: "musicFile" } as const;
  const lists: Record<string, ChoiceList> = {
    defenseTypes: choicesOf({ "0": "Light", "1": "Medium", "2": "Large" }),
    musicFiles: choicesOf({ "Sound\\Orc1.mp3": "Orc1" }),
  };
  const none = { findIn: () => undefined };
  const settings = new FieldValues(
    (name) => lists[name],
    none,
    () => true,
  );

  it("have editors of their own", () => {
    expect(settings.editorOf(fieldOf({ id: "f", ...armor }))).toBe("table");
    expect(settings.editorOf(fieldOf({ id: "f", ...music }))).toBe("text");
    expect(settings.editorOf(fieldOf({ id: "f", type: "string", meta: "color" }))).toBe("color");
  });

  it("show all the decimals that three would leave out", () => {
    expect(["0.05", "0.0625", "1.50000", "0.00001"].map((value) => settings.realOf(value))).toEqual(
      ["0.050", "0.0625", "1.500", "0.00001"],
    );
    expect(values.realOf("0.0625")).toBe("0.063");
  });

  it("have a table's numbers apart, and 0 for one that is not there", () => {
    expect(settings.textOf(fieldOf({ id: "f", ...armor, value: "1.00, 0.5,2" }))).toBe(
      "1.00, 0.5, 2",
    );
    expect(numbersOf("1, 0.5", 4)).toEqual(["1", "0.5", "0", "0"]);
    expect(numbersOf("1,2,3", 2)).toEqual(["1", "2", "3"]);
  });
});
