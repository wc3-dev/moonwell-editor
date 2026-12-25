import { describe, expect, it } from "vitest";
import type { TreeEntry } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { groupKeys, type Line, nextObject, treeLines } from "./tree.ts";

function entry(id: string, path: string[], name = id): TreeEntry {
  return {
    id,
    baseId: path[0] === "Custom" ? "hfoo" : null,
    name,
    suffix: "",
    path,
    changed: false,
    icon: "",
    iconModes: null,
    hidden: false,
  };
}

const entries = [
  entry("hfoo", ["Human", "Melee", "Units"], "Footman"),
  entry("h000", ["Custom", "Human", "Melee", "Units"], "Spearman"),
  entry("hkni", ["Human", "Melee", "Units"], "Knight"),
  entry("Hpal", ["Human", "Melee", "Heroes"], "Paladin"),
  entry("ogru", ["Orc", "Melee", "Units"], "Grunt"),
  entry("h001", ["Custom", "Orc", "Melee", "Units"], "Champion"),
];

/** Each row as a short text: `[+]`/`[-]` for an open/closed group, the id for an object. */
function shape(lines: Line[]): string[] {
  return lines.map((line) => {
    if (line.type === "group") return `${line.open ? "[-]" : "[+]"} ${line.name} ${line.count}`;
    return line.entry.id;
  });
}

const allOpen = () => true;

describe("the tree's rows", () => {
  it("put the standard objects grouped by path first, then the custom ones in the same folders, as World Editor does", () => {
    expect(shape(treeLines(entries, "unit", "", allOpen))).toEqual([
      `[-] ${t("tree.standard")} 4`,
      "[-] Human 3",
      "[-] Melee 3",
      "[-] Units 2",
      "hfoo",
      "hkni",
      "[-] Heroes 1",
      "Hpal",
      "[-] Orc 1",
      "[-] Melee 1",
      "[-] Units 1",
      "ogru",
      `[-] ${t("tree.custom")} 2`,
      "[-] Human 1",
      "[-] Melee 1",
      "[-] Units 1",
      "h000",
      "[-] Orc 1",
      "[-] Melee 1",
      "[-] Units 1",
      "h001",
    ]);
  });

  it("leave out what is inside a closed group", () => {
    const open = (key: string) => ["unit:Custom", "unit:Standard", "unit:Human"].includes(key);
    expect(shape(treeLines(entries, "unit", "", open))).toEqual([
      `[-] ${t("tree.standard")} 4`,
      "[-] Human 3",
      "[+] Melee 3",
      "[+] Orc 1",
      `[-] ${t("tree.custom")} 2`,
      "[+] Human 1",
      "[+] Orc 1",
    ]);
  });

  it("have no Custom group while the kind has no custom objects", () => {
    const standard = entries.filter((entry) => entry.path[0] !== "Custom");
    expect(shape(treeLines(standard, "unit", "", allOpen))[0]).toBe(`[-] ${t("tree.standard")} 4`);
  });

  it("hide every standard object while Standard is closed", () => {
    const open = (key: string) => key !== "unit:Standard";
    expect(shape(treeLines(entries, "unit", "", open))).toEqual([
      `[+] ${t("tree.standard")} 4`,
      `[-] ${t("tree.custom")} 2`,
      "[-] Human 1",
      "[-] Melee 1",
      "[-] Units 1",
      "h000",
      "[-] Orc 1",
      "[-] Melee 1",
      "[-] Units 1",
      "h001",
    ]);
  });

  it("open every group while filtering, and keep only the matches", () => {
    const closed = () => false;
    expect(shape(treeLines(entries, "unit", "KNI", closed))).toEqual([
      `[-] ${t("tree.standard")} 1`,
      "[-] Human 1",
      "[-] Melee 1",
      "[-] Units 1",
      "hkni",
    ]);
  });

  it("find an object by its name just as they show it", () => {
    const bolt = { ...entry("ANcb", ["Neutral"], "Storm Bolt"), suffix: "(Creep)" };
    const found = (text: string) => shape(treeLines([bolt], "ability", text, allOpen)).at(-1);
    expect(["Storm Bolt", "(creep)", "Storm Bolt (Creep)", "Creep Bolt"].map(found)).toEqual([
      "ANcb",
      "ANcb",
      "ANcb",
      undefined,
    ]);
  });

  it("key a group by the kind and its path", () => {
    expect(groupKeys("unit", entries[0] as TreeEntry)).toEqual([
      "unit:Standard",
      "unit:Human",
      "unit:Human/Melee",
      "unit:Human/Melee/Units",
    ]);
    // A custom object's folders are keyed under Custom, apart from the standard ones.
    expect(groupKeys("unit", entries[1] as TreeEntry)).toEqual([
      "unit:Custom",
      "unit:Custom/Human",
      "unit:Custom/Human/Melee",
      "unit:Custom/Human/Melee/Units",
    ]);
  });

  it("know a custom object by its base, whatever the folder of the custom ones is called", () => {
    const custom = { ...entry("h000", ["Eigene", "Human"], "Spearman"), baseId: "hfoo" };
    expect(groupKeys("unit", custom)).toEqual(["unit:Custom", "unit:Custom/Human"]);
    expect(shape(treeLines([custom], "unit", "", allOpen))).toEqual([
      `[-] ${t("tree.custom")} 1`,
      "[-] Human 1",
      "h000",
    ]);
  });
});

describe("↑ and ↓", () => {
  const lines = treeLines(entries, "unit", "", allOpen);

  it("move to the next or previous object, over group rows", () => {
    expect(nextObject(lines, "ogru", 1)).toBe("h000");
    expect(nextObject(lines, "hkni", 1)).toBe("Hpal");
    expect(nextObject(lines, "Hpal", -1)).toBe("hkni");
  });

  it("go all the way down the list, one object at a time", () => {
    const seen: string[] = [];
    let at: string | null = null;
    for (let step = 0; step < 10; step++) {
      const next = nextObject(lines, at, 1);
      if (!next) break;
      seen.push(next);
      at = next;
    }
    expect(seen).toEqual(["hfoo", "hkni", "Hpal", "ogru", "h000", "h001"]);
  });

  it("stop at either end", () => {
    expect(nextObject(lines, "h001", 1)).toBeUndefined();
    expect(nextObject(lines, "hfoo", -1)).toBeUndefined();
  });
});
