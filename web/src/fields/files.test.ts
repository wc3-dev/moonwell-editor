import { describe, expect, it } from "vitest";
import { byList, modelsFor, searchPaths } from "./files.ts";
import { fieldOf } from "./testing.ts";

const models = [
  "Abilities\\Spells\\Human\\HolyBolt\\HolyBolt.mdl",
  "Abilities\\Weapons\\FireBall\\FireBall.mdl",
  "Doodads\\Terrain\\Tree\\Tree.mdl",
  "Objects\\InventoryItems\\Tree\\Seed.mdl",
  "Objects\\Spawnmodels\\Human\\Blood.mdl",
  "Units\\Human\\Footman\\Footman.mdl",
  "Units\\Human\\Knight\\Knight.mdl",
];
const names = (paths: string[]) => paths.map((path) => path.replace(/^.*\\|\.\w+$/g, ""));
const none = () => Number.POSITIVE_INFINITY;

describe("a search of the game's files", () => {
  it("needs every word, with either slash", () => {
    expect(names(searchPaths(models, "human foot", 9, none))).toEqual(["Footman"]);
    expect(names(searchPaths(models, "units/human", 9, none))).toEqual(["Footman", "Knight"]);
    expect(searchPaths(models, "nothing", 9, none)).toEqual([]);
  });

  it("has the files so named before those in a folder so named", () => {
    expect(names(searchPaths(["A\\Tree\\Seed.mdl", ...models], "tree", 9, none))).toEqual([
      "Tree",
      "Seed",
      "Seed",
    ]);
  });

  it("gives no more than asked for", () => {
    expect(searchPaths(models, "", 2, none)).toEqual(models.slice(0, 2));
  });
});

describe("the files a field is likely to want", () => {
  const first = (kind: Parameters<typeof modelsFor>[0], id: string) =>
    names(searchPaths(models, "", 2, modelsFor(kind, fieldOf({ id }))));

  it("are first, and leave out none", () => {
    expect(first("unit", "umdl")).toEqual(["Footman", "Knight"]);
    expect(first("unit", "uspa")).toEqual(["Blood", "Footman"]);
    expect(first("unit", "ua1m")).toEqual(["FireBall", "HolyBolt"]);
    expect(first("item", "ifil")).toEqual(["Seed", "HolyBolt"]);
    expect(first("doodad", "dfil")).toEqual(["Tree", "Seed"]);
    expect(first("ability", "atat")).toEqual(["HolyBolt", "FireBall"]);
    expect(searchPaths(models, "", 99, modelsFor("unit", fieldOf({ id: "umdl" })))).toHaveLength(7);
  });

  it("are those of the other objects, for an icon", () => {
    const icons = ["BTNA.blp", "BTNB.blp", "BTNC.blp"];
    expect(searchPaths(icons, "", 9, byList(["btnc.blp", "BTNB.blp", "BTNC.blp"]))).toEqual([
      "BTNC.blp",
      "BTNB.blp",
      "BTNA.blp",
    ]);
  });
});
