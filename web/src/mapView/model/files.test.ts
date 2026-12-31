import { describe, expect, it } from "vitest";
import { mapPaths, texturePaths } from "./files.ts";
import type { HdMaps, LayerTexture } from "./layers.ts";

const filling = (texture: string | null, cliff = false) => ({ texture, cliff });

const named = (name: string | number): LayerTexture => ({ name, across: true, down: true });

describe("texturePaths", () => {
  it("gives an HD layer the HD version of a tree's texture first", () => {
    const tree = String.raw`ReplaceableTextures\LordaeronTree\LordaeronSnowTree`;
    expect(texturePaths(31, filling(tree), true)).toEqual([`${tree}_diffuse.blp`, `${tree}.blp`]);
    expect(texturePaths(31, filling(tree), false)).toEqual([`${tree}.blp`]);
    const cliff = filling(String.raw`TerrainArt\Icecrown\Ice_Cliff0.blp`, true);
    expect(texturePaths(11, cliff, true)).toEqual([
      String.raw`TerrainArt\Icecrown\Ice_Cliff0_diffuse.blp`,
      String.raw`TerrainArt\Icecrown\Ice_Cliff0.blp`,
    ]);
  });

  it("takes a file the model names as it is, and nothing for the team colour", () => {
    expect(texturePaths(String.raw`Textures\Footman.blp`, filling(null), true)).toEqual([
      String.raw`Textures\Footman.blp`,
    ]);
    expect(texturePaths(1, filling(null), false)).toEqual([]);
    expect(texturePaths(31, filling(null), false)).toEqual([]);
  });

  it("gives a cliff its cliff type's texture, whatever its HD model names", () => {
    const cliff = String.raw`TerrainArt\Dungeon\Dungeon_Cliff1.blp`;
    const tif = "ReplaceableTextures/Cliff/Cliff1_Diffuse.tif";
    const paths = [String.raw`TerrainArt\Dungeon\Dungeon_Cliff1_diffuse.blp`, cliff];
    expect(texturePaths(tif, filling(cliff, true), true)).toEqual(paths);
    expect(texturePaths("Textures/white.blp", filling(cliff, true), true)).toEqual(paths); // a city ramp's
    expect(texturePaths(tif, filling(cliff), true)).toEqual([tif]);
    expect(texturePaths(tif, filling(null, true), true)).toEqual([tif]);
  });

  it("takes the map's own cliff under its old name as it is, before the install's HD one there", () => {
    const own = String.raw`ReplaceableTextures\Cliff\Cliff1.blp`;
    const hdOwn = String.raw`ReplaceableTextures\Cliff\Cliff1_diffuse.blp`;
    expect(texturePaths(11, filling(own, true), true)).toEqual([own]);
    expect(texturePaths(11, filling(own, true), false)).toEqual([own]);
    expect(texturePaths(11, filling(hdOwn, true), true)).toEqual([hdOwn]);
    // A model that is no cliff has the install's.
    expect(texturePaths(11, filling(own), true)).toEqual([hdOwn, own]);
  });
});

describe("mapPaths", () => {
  const hd: HdMaps = {
    normal: named("Textures/normal.blp"),
    orm: null,
    emissive: null,
    baked: false,
    rim: null,
  };
  const layer = { texture: named("Textures/white.blp"), hd };

  it("takes the maps beside a texture the game fills in, else the model's own", () => {
    const cliff = filling(String.raw`TerrainArt\Dungeon\Dungeon_Cliff1.blp`, true);
    expect(mapPaths(layer, cliff, "normal")).toEqual([
      String.raw`TerrainArt\Dungeon\Dungeon_Cliff1_normal.blp`,
    ]);
    expect(mapPaths(layer, cliff, "orm")).toEqual([
      String.raw`TerrainArt\Dungeon\Dungeon_Cliff1_orm.blp`,
    ]);
    expect(mapPaths(layer, filling(null), "normal")).toEqual(["Textures/normal.blp"]);
    expect(mapPaths(layer, filling(null), "orm")).toEqual([]);
  });

  it("takes none for a cliff of the map's own that is no HD texture", () => {
    const own = (name: string) =>
      filling(String.raw`ReplaceableTextures\Cliff` + `\\${name}.blp`, true);
    expect(mapPaths(layer, own("Cliff1"), "normal")).toEqual([]);
    expect(mapPaths(layer, own("Cliff1"), "orm")).toEqual([]);
    expect(mapPaths(layer, own("Cliff1_diffuse"), "orm")).toEqual([
      String.raw`ReplaceableTextures\Cliff\Cliff1_orm.blp`,
    ]);
  });

  it("gives none for a Classic layer", () => {
    expect(mapPaths({ ...layer, hd: null }, filling(null), "normal")).toEqual([]);
  });
});
