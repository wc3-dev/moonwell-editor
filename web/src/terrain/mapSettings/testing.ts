/** For the tests of what changes the tileset: a map that has one. */
import type { GraphicsMode, TilesetView } from "../../bridge/index.ts";
import { answered } from "../../bridge/testing.ts";

const everyMode: GraphicsMode[] = ["sd", "hd", "de"];
const tile = (id: string, name: string, modes = everyMode) => ({
  id,
  name,
  texture: "",
  inMap: true,
  buildable: true,
  modes,
});
/** Lordaeron Summer with two tiles and two cliff types, one of which no ground has. */
export const tileset: TilesetView = {
  tileset: "L",
  tiles: [
    { id: "Ldrt", corners: 5 },
    { id: "Lgrs", corners: 1 },
  ],
  cliffs: [
    { id: "CLdi", corners: 1 },
    { id: "CLgr", corners: 0 },
  ],
  tilesets: [
    {
      letter: "L",
      name: "Lordaeron Summer",
      tiles: ["Ldrt", "Lgrs"],
      cliffs: ["CLdi"],
      modes: ["sd", "hd", "de"],
    },
  ],
  allTiles: [tile("Ldrt", "Dirt"), tile("Lgrs", "Grass", ["hd", "de"])],
  allCliffs: [
    { id: "CLdi", name: "Dirt Cliff", texture: "", groundTile: "Ldrt", modes: ["de"] },
    { id: "CLgr", name: "Grass Cliff", texture: "", groundTile: "Lgrs", modes: everyMode },
  ],
};
export const hasTileset = { "terrain.tileset": () => answered(tileset) };
