import { beforeEach, expect, it, vi } from "vitest";
import type { Scene } from "../../bridge/index.ts";
import { allLayers } from "../layers.ts";
import type { Shown } from "../shown.ts";
import { readTerrain, wholeOf } from "../terrain.ts";
import { terrainBytes } from "../testing.ts";
import { MapRenderer } from "./renderer.ts";
import { anyGl } from "./testing.ts";

vi.mock("./program.ts", () => ({
  fullScreen: "",
  program: () => ({}),
  floatTexture: () => ({}),
  floatRows: () => {},
  maskTexture: () => ({}),
  byteTexture: () => ({}),
  numberTexture: () => ({}),
  plainTexture: () => ({}),
}));

const light = { toward: [0, 0, 1], color: [1, 1, 1], ambient: [0, 0, 0], sky: 0 };
/** A map of 4 by 4 tiles, none of them with water. */
const dry = (mode: Scene["mode"]): Shown => ({
  scene: {
    mode,
    tileset: "L",
    textures: [],
    cliffs: [],
    regions: [],
    cameras: [],
    water: { texture: "Water", frames: 3, rate: 15, tint: -1 },
    lights: { terrain: light, units: light, sky: "", waterSky: "" },
  } as unknown as Scene,
  terrain: readTerrain(
    terrainBytes(5, 5, () => 0),
    0,
    0,
  ),
  things: new Map(),
  layers: allLayers,
  lights: null,
  pathing: null,
  chosen: [],
  faint: false,
  marked: [],
  drafts: [],
  ghosts: [],
  outlines: [],
});
/** What `groundRules.wet` is on: a tile with water at one of its corners. */
const water = 9;

let asked: string[];
beforeEach(() => {
  asked = [];
  vi.stubGlobal("fetch", async (path: string) => {
    asked.push(path);
    return new Response(null, { status: 404 });
  });
});

it.each([
  ["sd", ["Water00.blp", "Water01.blp", "Water02.blp"]],
  ["de", ["Water00.blp"]],
] as const)(
  "loads the water's pictures once a map gets its first water, in %s",
  async (mode, wanted) => {
    const shown = dry(mode);
    const asks = { file: (path: string) => path, redraw: () => {}, changed: () => {} };
    const renderer = new MapRenderer(anyGl().gl, shown, asks, [0, 0]);
    const frames = async () => {
      await new Promise((resolve) => setTimeout(resolve, 5));
      return asked.filter((path) => /^Water\d/.test(path));
    };
    /** Paints water on a tile. */
    const paint = (tile: number) => {
      shown.terrain.tiles[tile] = water;
      const ground = { area: wholeOf(shown.terrain), tiles: true, dark: false };
      const rest = { cliffs: false, things: false, marks: false, pathing: false };
      return renderer.take({ ground, ...rest }, [0, 0]);
    };
    expect(await frames()).toEqual([]);
    await paint(5);
    expect(await frames()).toEqual(wanted);
    // They are there now.
    await paint(6);
    expect(await frames()).toEqual(wanted);
  },
);
