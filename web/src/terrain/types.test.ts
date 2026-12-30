import { describe, expect, it } from "vitest";
import { matching, randomCreeps, randomItems, randomOf } from "./types.ts";

const ids = (listed: { entry: { id: string } }[]) => listed.map(({ entry }) => entry.id);

describe("the ids that stand for one picked by chance", () => {
  it("are as the game reads them", () => {
    const items = ids([...randomItems]);
    expect(items).toHaveLength(8 * 8);
    // Of any class first, and then by class: permanent, level 1.
    expect(items.slice(0, 2)).toEqual(["YYI1", "YYI2"]);
    expect(items).toContain("YiI1");
    expect(ids([...randomCreeps])).toEqual([1, 2, 3, 4, 5, 6, 7, 8, 9].map((at) => `YYU${at}`));
    expect(ids(randomOf("unit"))).toEqual(["uDNR", "bDNR"]);
    expect(ids(randomOf("doodad"))).toEqual([]);
  });
});

describe("a list of types", () => {
  const types = [
    { key: "hkni", name: "Knight" },
    { key: "Udea", name: "Death Knight" },
    { key: "hfoo", name: "Footman" },
    { key: "h000", name: "Knight" },
  ];
  const find = (text: string) => matching(types, text).map(({ key }) => key);

  it("has what starts with the text before what holds it, by name and then by id", () => {
    expect(find(" KNI")).toEqual(["h000", "hkni", "Udea"]);
    expect(find("hfoo")).toEqual(["hfoo"]);
    expect(find("")).toEqual(["Udea", "hfoo", "h000", "hkni"]);
  });
});
