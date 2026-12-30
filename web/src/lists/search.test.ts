import { describe, expect, it } from "vitest";
import { type Listed, searchIn } from "./search.ts";
import { entryOf } from "./testing.ts";

const melee = ["Human", "Melee", "Units"];
const objects: Listed[] = [
  { kind: "unit", entry: entryOf("hfoo", "Footman", { path: melee }) },
  { kind: "unit", entry: entryOf("hman", "Manticore", { path: melee }) },
  { kind: "unit", entry: entryOf("hrif", "Rifleman", { path: melee }) },
  { kind: "unit", entry: entryOf("h000", "Footman Deluxe", { baseId: "hfoo" }) },
  { kind: "upgrade", entry: entryOf("Rhme", "Iron Forged Swords", { path: ["Human"] }) },
  { kind: "ability", entry: entryOf("Afoo", "Defend", { suffix: "(Footman)" }) },
];
const find = (text: string, limit = 10) =>
  searchIn(objects, text, limit).map(({ entry }) => entry.id);

describe("a search of the lists", () => {
  it("has the object with that id first", () => {
    expect(find("hfoo")).toEqual(["hfoo"]);
    expect(find("H000")).toEqual(["h000"]);
  });

  it("has names that start with the word before those that hold it, and the map's own first of equals", () => {
    expect(find("foot")).toEqual(["h000", "hfoo", "Afoo"]);
    expect(find("man")).toEqual(["hman", "h000", "Afoo", "hfoo", "hrif", "Rhme"]);
  });

  it("needs every word, in the name, the id or the folders", () => {
    expect(find("foot hum")).toEqual(["hfoo"]);
    expect(find("hum foot")).toEqual(["hfoo"]);
    expect(find("foot orc")).toEqual([]);
    expect(find("human swords")).toEqual(["Rhme"]);
  });

  it("finds nothing for nothing, and no more than asked for", () => {
    expect(find("  ")).toEqual([]);
    expect(find("foot", 1)).toEqual(["h000"]);
  });
});
