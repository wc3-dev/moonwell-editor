import { describe, expect, it } from "vitest";
import type { TilesetEdit } from "../bridge.gen.ts";
import { fromPicture, onPicture } from "./minimap.ts";
import { listed, shifted, sizedMap, unlisted } from "./wholeMap.ts";

const edit: TilesetEdit = {
  tileset: "L",
  tiles: ["Ldrt", "Lgrs", "Lrok"],
  cliffs: ["CLdi"],
  replaceTiles: {},
  replaceCliffs: {},
};

describe("a new map size", () => {
  it("counts what is added and left outside", () => {
    const bounds = { addLeft: 32, addBottom: 0, addRight: -64, addTop: 0 };
    expect(sizedMap(128, 96, { ...bounds, left: 6, bottom: 4, right: 6, top: 8 })).toEqual({
      columns: 96,
      rows: 96,
      playColumns: 84,
      playRows: 84,
    });
  });
});

describe("a tileset's edit", () => {
  it("moves a type in the list, not past its ends", () => {
    expect(shifted(edit.tiles, 0, 1)).toEqual(["Lgrs", "Ldrt", "Lrok"]);
    expect(shifted(edit.tiles, 0, -1)).toEqual(edit.tiles);
  });

  it("lists a cliff type's tile with it", () => {
    const cliff = { id: "CLgr", name: "", texture: "", groundTile: "Lgrd" };
    expect(listed(edit, "CLgr", cliff)).toMatchObject({
      cliffs: ["CLdi", "CLgr"],
      tiles: ["Ldrt", "Lgrs", "Lrok", "Lgrd"],
    });
  });

  it("gives the ground of a type taken off another, through a second one taken off", () => {
    const once = unlisted(edit, "Lgrs", false, "Lrok");
    expect(once.replaceTiles).toEqual({ Lgrs: "Lrok" });
    const twice = unlisted(once, "Lrok", false);
    expect(twice.tiles).toEqual(["Ldrt"]);
    expect(twice.replaceTiles).toEqual({ Lgrs: "Ldrt", Lrok: "Ldrt" });
  });
});

describe("the minimap", () => {
  const map = { left: -1024, bottom: -512, right: 1024, top: 512 };

  it("is north up and letterboxed", () => {
    expect(onPicture(map, 256, -1024, 512)).toEqual([0, 64]);
    expect(onPicture(map, 256, 1024, -512)).toEqual([256, 192]);
  });

  it("gives the point under a pixel, kept to the map", () => {
    expect(fromPicture(map, 256, 128, 128)).toEqual([0, 0]);
    expect(fromPicture(map, 256, 0, 0)).toEqual([-1024, 512]);
  });
});
