import { mat4, vec4 } from "gl-matrix";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { Scene } from "../../bridge/index.ts";
import { towardCamera } from "../camera.ts";
import { allLayers } from "../layers.ts";
import type { Shown } from "../shown.ts";
import { readTerrain, wholeOf } from "../terrain.ts";
import { footman, terrainBytes } from "../testing.ts";
import { DecalLayer } from "./decals.ts";
import { FlatPass } from "./flat.ts";
import { FogPass } from "./fogPass.ts";
import { GroundLayer } from "./ground.ts";
import { MarksLayer } from "./marks.ts";
import { ModelStore, type StoredModel } from "./modelStore.ts";
import { ModelLayer } from "./models.ts";
import { OverlayPass } from "./overlayPass.ts";
import { MapRenderer } from "./renderer.ts";
import { anyGl } from "./testing.ts";
import { WaterLayer } from "./water.ts";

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
/** A map of 4 by 4 tiles, or of more corners a side, none of them with water. */
const dry = (mode: Scene["mode"], corners = 5): Shown => ({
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
    terrainBytes(corners, corners, () => 0),
    -(corners - 5) * 64,
    -(corners - 5) * 64,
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
afterEach(() => {
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

const nobody = { read: async () => null, redraw: () => {}, changed: () => {} };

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

it.each(["sd", "hd", "de"] as const)(
  "has the water take another look with the pictures it has, in %s",
  async (mode) => {
    const shown = dry(mode);
    shown.terrain.tiles[5] = water;
    const read = async (path: string) => {
      asked.push(path);
      return null;
    };
    const renderer = new MapRenderer(
      anyGl().gl,
      shown,
      { read, redraw: () => {}, changed: () => {} },
      [0, 0],
    );
    await renderer.allLoaded();
    await new Promise((resolve) => setTimeout(resolve, 5));
    asked = [];
    const blue = { ...shown.scene.water, tint: 0xff0000ff };
    shown.scene = { ...shown.scene, water: blue };
    const all = { ground: "all", cliffs: true, things: true, marks: true, pathing: true } as const;
    await renderer.take(all, [0, 0]);
    const layers = renderer as unknown as { water: WaterLayer; waterShadows: DecalLayer | null };
    expect(layers.water.look).toBe(blue);
    expect(layers.waterShadows?.water).toBe(mode === "sd" ? blue : undefined);
    expect(asked).toEqual([]);
  },
);

it.each(["sd", "hd", "de"] as const)(
  "has the foam go along with the shore when only the ground is another, in %s",
  async (mode) => {
    /** Its bottom right and top right corners are deep, so its shore runs straight up. */
    const deep = water | (10 << 4);
    const shown = dry(mode);
    const names = ["straight", "inside", "outside"].map((kind) => [kind, `${kind}.mdl`]);
    const shore = Object.fromEntries(names);
    shown.scene = { ...shown.scene, water: { ...shown.scene.water, shore } } as Scene;
    shown.terrain.tiles[5] = deep;
    const foam = (renderer: MapRenderer) =>
      (renderer as unknown as Record<"terrainModels", ModelLayer>).terrainModels.batches.map(
        ({ model, instances }) => [model, Array.from(instances)],
      );
    const renderer = new MapRenderer(anyGl().gl, shown, nobody, [0, 0]);
    const before = foam(renderer);
    shown.terrain.tiles[5] = water;
    shown.terrain.tiles[10] = shown.terrain.tiles[11] = deep;
    const ground = { area: wholeOf(shown.terrain), tiles: true, dark: false };
    const rest = { cliffs: false, things: false, marks: false, pathing: false };
    await renderer.take({ ground, ...rest }, [0, 0]);
    expect(foam(renderer)).not.toEqual(before);
    expect(foam(renderer)).toEqual(foam(new MapRenderer(anyGl().gl, shown, nobody, [0, 0])));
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

it.each([3, 1])("has the waves move over water with %i pictures", (frames) => {
  const shown = dry("de");
  shown.scene = { ...shown.scene, water: { ...shown.scene.water, frames } };
  shown.terrain.tiles[5] = water;
  expect(new MapRenderer(anyGl().gl, shown, nobody, [0, 0]).moving).toBe(true);
});

it.each([
  ["a map of 192 tiles seen whole", { y: 0, distance: 23412, pitch: 1.5 }, [12000, 0]],
  // The eye flies 600 over the ground at 0, 0 and looks north, at the ground 9500 away.
  [
    "the ground before a low camera",
    { y: 9481, distance: 9500, pitch: Math.asin(600 / 9500) },
    [0, 1000],
  ],
] as const)("has the sun see %s", (_, view, [x, y]) => {
  const cast = vi.spyOn(GroundLayer.prototype, "cast").mockImplementation(() => {});
  const renderer = new MapRenderer(anyGl().gl, dry("hd", 193), nobody, [0, 0]);
  renderer.draw({ x: 0, z: 0, yaw: 0, ...view }, 800, 600);
  const [sun = mat4.create()] = cast.mock.lastCall ?? [];
  // What the sun sees lies from -1 to 1 either way.
  const [across = 0, up = 0] = vec4.transformMat4(vec4.create(), [x, y, 0, 1], sun);
  expect(Math.max(Math.abs(across), Math.abs(up))).toBeLessThanOrEqual(1);
});

const looking = { x: 256, y: 256, z: 0, distance: 1650, yaw: 0, pitch: 1 };
const far = { linearStart: 1000, linearEnd: 3000, heightStart: 0, heightEnd: 0 };
const fog = { color: 0, style: 0, start: 1000, end: 3000, density: 0.5, most: 1, ...far };

/** What a frame of a foggy map with water and the pathing on it draws, in its order, and what each paints. */
function foggy(mode: Scene["mode"], ghosts: Shown["ghosts"] = []) {
  const plain = dry(mode);
  plain.terrain.tiles[5] = water;
  const layers = { ...allLayers, fog: true, pathing: "ground" as const };
  const shown = { ...plain, scene: { ...plain.scene, fog }, layers, ghosts };
  const renderer = new MapRenderer(anyGl().gl, shown, nobody, [0, 0]);
  const order: string[] = [];
  const paints = (light: { overlay: unknown }) => (light.overlay ? " paints" : "");
  const ground = vi.spyOn(GroundLayer.prototype, "draw");
  ground.mockImplementation((_, light) => void order.push(`ground${paints(light)}`));
  const sea = vi.spyOn(WaterLayer.prototype, "draw");
  sea.mockImplementation((_, light) => void order.push(`water${paints(light)}`));
  vi.spyOn(MarksLayer.prototype, "draw").mockImplementation(() => void order.push("marks"));
  vi.spyOn(FogPass.prototype, "draw").mockImplementation(() => void order.push("fog"));
  vi.spyOn(OverlayPass.prototype, "draw").mockImplementation(() => void order.push("overlay"));
  return { renderer, order };
}

it("paints regions, pathing and grid once over land and water, and the marks over the fog and the water", () => {
  const { renderer, order } = foggy("de");
  renderer.draw(looking, 800, 600);
  expect(order).toEqual(["ground", "fog", "overlay", "water paints", "marks"]);
});

it("has Classic's surfaces paint them, as each has the fog in it", () => {
  const { renderer, order } = foggy("sd");
  renderer.draw(looking, 800, 600);
  expect(order).toEqual(["ground paints", "marks", "water paints"]);
});

it.each(["sd", "de"] as const)(
  "has what is to be placed in the fog as the things are, in %s",
  (mode) => {
    const { renderer } = foggy(mode, [footman()]);
    const draw = vi.spyOn(ModelLayer.prototype, "draw").mockImplementation(() => {});
    renderer.draw(looking, 800, 600);
    // The ghosts come last, what is solid of them and what blends at once.
    const [, light, parts] = draw.mock.lastCall ?? [];
    expect(parts).toEqual(["solid", "blended"]);
    expect(light?.fog).toMatchObject({ start: 1000, end: 3000 });
  },
);

it("gives no picture when the context is lost before it is read back", async () => {
  // Node has none.
  vi.stubGlobal(
    "ImageData",
    class {
      constructor(readonly data: Uint8ClampedArray) {}
    },
  );
  let lost = false;
  const gl = new Proxy(anyGl().gl, {
    get: (on, name) => (name === "isContextLost" ? () => lost : Reflect.get(on, name)),
  });
  const renderer = new MapRenderer(gl, dry("sd"), nobody, [0, 0]);
  expect(await renderer.picture(4)).not.toBeNull();
  const picture = renderer.picture(4);
  lost = true;
  expect(await picture).toBeNull();
});

it("says once all is there that it was asked to draw, also what an edit brought", async () => {
  const shown = dry("sd");
  shown.scene.textures = [{ tileId: "Lgrs", path: "Grass.blp", extended: false }];
  const waiting = new Map<string, () => void>();
  const read = (path: string) =>
    new Promise<null>((done) => {
      if (/Grass|Tree/.test(path)) waiting.set(path, () => done(null));
      else done(null);
    });
  const renderer = new MapRenderer(anyGl().gl, shown, { ...nobody, read }, [0, 0]);
  const all = vi.fn();
  void renderer.allLoaded().then(all);
  shown.things = new Map([[1, footman({ kind: "destructable", model: "Tree.mdl" })]]);
  const rest = { ground: null, cliffs: false, marks: false, pathing: false };
  void renderer.take({ ...rest, things: true }, [0, 0]);
  const comes = async (path: string) => {
    await vi.waitFor(() => expect([...waiting.keys()]).toContain(path));
    waiting.get(path)?.();
    await new Promise((done) => setTimeout(done, 5));
  };
  await comes("Grass.blp");
  expect(all).not.toHaveBeenCalled();
  await comes("Tree.mdl");
  await vi.waitFor(() => expect(all).toHaveBeenCalledOnce());
});

it("draws a crowd of models once a frame, however much of it covers itself", async () => {
  const sides = [-500, 0, 0, 500, 0, 0, 0, 0, 900];
  const layer = {
    ...{ noDepth: false, overAll: false, twoSided: true, blend: 0, texture: { name: "Bark.blp" } },
    ...{ hd: null, pages: null, images: null, look: 0 },
  };
  const geoset = {
    solid: true,
    layers: [layer],
    positions: sides,
    normals: sides,
    indices: [0, 1, 2],
    look: 0,
  };
  const animation = { frames: 1, poses: new Float32Array(), boneTexels: 0, rate: 30, stride: 0 };
  const stored = {
    model: { geosets: [geoset], emitters: [], links: [], effects: false, animation, loop: 0 },
    ...{ geosets: [{ page: { vao: {} }, first: 0, start: 0 }], emitters: [], poses: null },
    looks: { first: 0, texels: 4, rows: 1 },
  };
  vi.spyOn(ModelStore.prototype, "model").mockResolvedValue(stored as unknown as StoredModel);
  const shown = dry("sd");
  shown.things = new Map(
    Array.from({ length: 40 }, (_, number) => [number, footman({ number, x: 0, y: 0 })]),
  );
  const draws: unknown[] = [];
  const gl = new Proxy(anyGl().gl, {
    get: (target, name) =>
      name === "drawElementsInstanced"
        ? (...given: unknown[]) => draws.push(given.at(-1))
        : Reflect.get(target, name),
  });
  const renderer = new MapRenderer(gl, shown, nobody, [0, 0]);
  await renderer.allLoaded();
  renderer.draw({ x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: 0.5 }, 100, 100);
  expect(draws).toEqual([40]);
});

it("goes over the things on the map once for all models that were missing since the last frame", async () => {
  const lay = vi.spyOn(DecalLayer.prototype, "lay");
  const shown = dry("sd");
  const types = Array.from({ length: 40 }, (_, at) => at + 1);
  shown.things = new Map(
    types.map((number) => [number, footman({ number, model: `War3mapImported\\${number}.mdx` })]),
  );
  const renderer = new MapRenderer(anyGl().gl, shown, nobody, [0, 0]);
  const before = lay.mock.calls.length;
  await renderer.allLoaded();
  const view = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: 1 };
  renderer.draw(view, 100, 100);
  renderer.draw(view, 100, 100);
  // The shadows on the ground and those on the water.
  expect(lay.mock.calls.length - before).toBe(2);
});
