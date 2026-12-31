import { describe, expect, it } from "vitest";
import {
  asVariations,
  buttonsFirst,
  byList,
  mapPaths,
  modelsFor,
  pathKey,
  searchPaths,
  valueKey,
} from "./files.ts";
import { fieldOf, importOf } from "./testing.ts";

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

describe("the map's own files", () => {
  const files = [
    importOf("war3mapImported\\Ship.mdx"),
    importOf("war3mapImported\\Ship_Portrait.mdx"),
    importOf("war3mapImported\\Hull.blp"),
    importOf("war3mapImported\\BTNShip.tga"),
    importOf("ReplaceableTextures\\CommandButtonsDisabled\\DISBTNShip.blp"),
    importOf("war3mapImported\\horn.wav", { kind: "sound" }),
  ];

  it("are offered by what a field names, without those that the game finds by another's name", () => {
    expect(mapPaths(files, "model", "de")).toEqual(["war3mapImported\\Ship.mdx"]);
    const icons = mapPaths(files, "icon", "de");
    expect(searchPaths(icons, "", 9, buttonsFirst)).toEqual([
      "war3mapImported\\BTNShip.tga",
      "war3mapImported\\Hull.blp",
    ]);
  });

  it("take the place of the game's by any ending of a picture that the game finds them by", () => {
    const game = "ReplaceableTextures\\CommandButtons\\BTNFootman.blp";
    for (const end of ["dds", "tga", "tif", "BLP"]) {
      expect(pathKey(game.replace("blp", end))).toBe(pathKey(game));
    }
    expect(mapPaths([importOf("BTNA.dds"), importOf("BTNA.blp")], "icon", "de")).toEqual([
      "BTNA.dds",
    ]);
  });

  it("are offered once, and only where they show", () => {
    const icon = "BTNA.blp";
    const versions = [
      importOf(icon, { path: `_HD.w3mod\\${icon}`, mode: "hd" }),
      importOf(icon.toLowerCase()),
      importOf("BTNOfHd.blp", { mode: "hd" }),
      importOf("BTNOfTeens.blp", { teen: true }),
      importOf("BTNGerman.blp", { locale: "deDE" }),
      importOf("BTNGone.blp", { size: null }),
    ];
    expect(mapPaths(versions, "icon", "hd")).toEqual([icon, "BTNOfHd.blp"]);
    expect(mapPaths(versions, "icon", "sd")).toEqual(["btna.blp"]);
  });
});

describe("the map's own music", () => {
  it("is offered for music alone, and is found by its own ending", () => {
    const files = [
      importOf("war3mapImported\\Theme.mp3", { kind: "sound" }),
      importOf("war3mapImported\\Icon.blp"),
    ];
    expect(mapPaths(files, "music", "sd")).toEqual(["war3mapImported\\Theme.mp3"]);
    expect(mapPaths(files, "texture", "sd")).toEqual(["war3mapImported\\Icon.blp"]);
    expect(valueKey("Sound/Theme.MP3", "music")).toBe("sound\\theme.mp3");
  });
});

describe("the models of a kind with variations", () => {
  const named = (...paths: string[]) => paths.map(asVariations(paths));

  it("are named once, without number and extension, and others by their paths", () => {
    expect(named("A\\Oak0.mdl", "A\\oak1.MDX", "A\\Oak.mdl", "B\\Oak1.mdl", "B\\Rock.mdl")).toEqual(
      [...["A\\Oak", "A\\oak", "A\\Oak", "B\\Oak1.mdl", "B\\Rock.mdl"]],
    );
  });

  it("have numbers of two digits, and digits in their names", () => {
    const [first = "", ...others] = ["0", "1", "10", "11"].map((at) => `Oak${at}.mdl`);
    expect(named(first, ...others)).toEqual(["Oak", "Oak", "Oak", "Oak"]);
    expect(named("Oak20.mdl", "Oak21.mdl", "Oak2.mdl")).toEqual(["Oak2", "Oak2", "Oak2"]);
    expect(named("Oak00.mdl", "Oak01.mdl")).toEqual(["Oak0", "Oak0"]);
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
