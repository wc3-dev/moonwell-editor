import { beforeEach, expect, it, vi } from "vitest";
import type { Scene } from "../../bridge/index.ts";
import { towardCamera } from "../camera.ts";
import { allLayers } from "../layers.ts";
import type { Shown } from "../shown.ts";
import { readTerrain, wholeOf } from "../terrain.ts";
import { terrainBytes } from "../testing.ts";
import { FlatPass } from "./flat.ts";
import type { ModelLayer } from "./models.ts";
import { MapRenderer } from "./renderer.ts";
import { anyGl } from "./testing.ts";

vi.mock("./program.ts", () => ({
  fullScreen: "",
  shaders: () => [],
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
  hidden: new Set(),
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
});

it.each([
  ["sd", ["Water00.blp", "Water01.blp", "Water02.blp"]],
  ["de", ["Water00.blp"]],
] as const)(
  "loads the water's pictures once a map gets its first water, in %s",
  async (mode, wanted) => {
    const shown = dry(mode);
    const read = async (path: string) => {
      asked.push(path);
      return null;
    };
    const asks = { read, redraw: () => {}, changed: () => {} };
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

it("says that the map looks another way from above once its light at noon is another", async () => {
  const changed = vi.fn();
  const shown = dry("sd");
  const asks = { read: async () => null, redraw: () => {}, changed };
  const renderer = new MapRenderer(anyGl().gl, shown, asks, [0, 0]);
  await vi.waitFor(() => expect(renderer.loading).toBe(false));
  changed.mockClear();
  // As `MapView.light` does it once an edit has changed the map's light.
  const dim = { ...light, color: [0.1, 0.1, 0.1] };
  const lights = { ...shown.scene.lights, terrain: dim, units: dim } as Scene["lights"];
  shown.scene = { ...shown.scene, lights };
  shown.lights = lights;
  renderer.update("lights");
  await new Promise((done) => setTimeout(done, 20));
  expect(changed).toHaveBeenCalled();
});

it("picks what faces the camera as the camera sees it, also after the minimap's picture", () => {
  const asks = { read: async () => null, redraw: () => {}, changed: () => {} };
  const renderer = new MapRenderer(anyGl().gl, dry("sd"), asks, [0, 0]);
  const { things, helpers } = renderer as unknown as Record<"things" | "helpers", ModelLayer>;
  const view = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: 1 };
  renderer.draw(view, 100, 100);
  renderer.picture(64).catch(() => {});
  renderer.pickAt(view, 100, 100, 50, 50);
  for (const { camera } of [things, helpers]) expect([...camera]).toEqual([...towardCamera(view)]);
});

it("has a brush's outline and the bounds come down to the ground when the water is hidden", () => {
  const set = vi.spyOn(FlatPass.prototype, "set");
  const heightOf = (name: string) =>
    set.mock.calls.findLast(([part]) => part === name)?.[1].numbers[2];
  const [bed, surface] = [-256, -89.6];
  const shown = dry("sd");
  const edges = { left: 128, bottom: 128, right: 256, top: 256 };
  shown.scene = { ...shown.scene, bounds: { playable: edges, camera: edges } };
  shown.terrain = readTerrain(
    terrainBytes(
      5,
      5,
      () => bed,
      () => surface,
    ),
    0,
    0,
  );
  shown.outlines = [
    [
      [128, 128],
      [256, 128],
      [256, 256],
    ],
  ];
  const asks = { read: async () => null, redraw: () => {}, changed: () => {} };
  const renderer = new MapRenderer(anyGl().gl, shown, asks, [0, 0]);
  const heights = () => ["outlines", "bounds"].map(heightOf);
  const lift = 6;
  expect(heights()).toEqual([surface, surface].map((z) => expect.closeTo(z + lift)));
  shown.layers = { ...allLayers, water: false };
  renderer.update("layers");
  expect(heights()).toEqual([bed, bed].map((z) => expect.closeTo(z + lift)));
  renderer.dispose();
  set.mockRestore();
});
