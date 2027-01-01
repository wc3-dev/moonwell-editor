import { mat4 } from "gl-matrix";
import { describe, expect, it, vi } from "vitest";
import type { PlacedThing } from "../../bridge/index.ts";
import type { ParsedModel } from "../model/mdx.ts";
import { type MapModel, mapModel } from "../model/model.ts";
import { footman } from "../testing.ts";
import type { DepthTrial } from "./ahead.ts";
import { type Batch, thingBatches } from "./batches.ts";
import type { Land } from "./land.ts";
import type { Lighting } from "./lighting.ts";
import type { ModelKit } from "./modelKit.ts";
import type { ModelFrame, ModelPass } from "./modelPass.ts";
import type { StoredModel } from "./modelStore.ts";
import { ModelLayer, type Part } from "./models.ts";
import type { Standing } from "./posed.ts";
import { anyGl, type FakeFloats } from "./testing.ts";

vi.mock("./program.ts", async () => (await import("./testing.ts")).floatTextures);

/** A model of one triangle that reaches 100 over the ground, or of nothing. */
const triangle = (path: string, layers: object[] = []) => {
  const positions = Float32Array.from([0, 0, 0, 100, 0, 0, 0, 0, 50]);
  const geosets = path.startsWith("Nothing")
    ? []
    : [{ solid: true, layers, positions, normals: positions, indices: [0, 1, 2] }];
  const animation = { frames: 1, poses: new Float32Array(), boneTexels: 0 };
  const model = { geosets, links: [], emitters: [], effects: false, animation };
  return { model: model as unknown as MapModel, geosets: [{}], emitters: [] };
};

/** A layer of models whose files arrive when the test says so, and what it draws of which of them. */
function layer(look?: object) {
  const { gl: any, deleted } = anyGl();
  const clear = vi.fn();
  const gl = new Proxy(any, {
    get: (target, name) => (name === "clear" ? clear : Reflect.get(target, name)),
  });
  const arrivals = new Map<string, () => void>();
  const asked: string[] = [];
  const drawn: Standing[] = [];
  /** What was drawn ahead of them, and how each geoset was drawn after. */
  const ahead: unknown[] = [];
  const ways: Parameters<ModelPass["draw"]>[3][] = [];
  let sheet: FakeFloats | null = null;
  const kit = {
    pbr: false,
    store: {
      model: (path: string) => {
        asked.push(path);
        return new Promise((arrive) => {
          arrivals.set(path, () =>
            arrive(triangle(path, look && [look]) as unknown as StoredModel),
          );
        });
      },
      send: () => null,
      texture: async () => ({}),
      // Whatever has no layers shows as much as the test needs.
      isClear: () => false,
    },
    geosets: {
      begin: (frame: ModelFrame) => {
        sheet = frame.sheet as unknown as FakeFloats;
      },
      use: (standing: Standing) => drawn.push(standing),
      draw: (...[, , , way]: Parameters<ModelPass["draw"]>) => void ways.push(way),
    },
    shape: { begin: () => {}, add: (...each: unknown[]) => void ahead.push(each), draw: () => {} },
    trial: {
      result: "same" as DepthTrial["result"],
      by: (draw: () => void) => draw(),
    },
    ways,
    ahead,
  };
  const land = { terrain: { left: 0, bottom: 0 }, textures: {}, reach: 0 } as unknown as Land;
  const failed = vi.fn();
  const made = new ModelLayer(gl, land, kit as unknown as ModelKit, () => {}, failed);
  const everything = mat4.ortho(mat4.create(), -5000, 5000, -5000, 5000, -5000, 5000);
  return {
    layer: made,
    ...{ clear, kit, everything },
    asked,
    deleted,
    failed,
    arrive: async (path: string) => {
      arrivals.get(path)?.();
      await new Promise((resolve) => setTimeout(resolve));
    },
    /** Where along x the copies drawn stand, by the texture they are read from. */
    draw: (finest = 0) => {
      drawn.length = 0;
      const light = { eye: [0, 0, 0] } as unknown as Lighting;
      made.draw(everything, light, ["solid"], undefined, undefined, finest);
      return drawn.map(({ first, room }) =>
        [...room.kept.subarray(0, room.count)].map(
          (copy) => sheet?.texels[(first + copy) * 20 + 3],
        ),
      );
    },
    /** Where the copies of each that is drawn begin in that texture. */
    places: () => drawn.map(({ first }) => first),
  };
}

const at = (model: string, number: number, x: number) => footman({ model, number, x });

describe("ModelLayer.replace", () => {
  const trees = [at("Tree.mdl", 1, 10), at("Tree.mdl", 2, 20)];
  const rocks = [at("Rock.mdl", 3, 30)];
  const batchesOf = (things: PlacedThing[], old: Batch[] = []) => thingBatches(things, old);

  it("draws a batch's copies at once where it draws others of its key, and leaves the rest alone", async () => {
    const { layer: models, arrive, draw, asked, places } = layer();
    models.replace(batchesOf([...trees, ...rocks]));
    void models.load([0, 0]);
    await arrive("Tree.mdl");
    await arrive("Rock.mdl");
    expect(draw()).toEqual([[10, 20], [30]]);
    const [, rocksAt] = places();

    models.replace(batchesOf([...trees, at("Tree.mdl", 4, 40), ...rocks], models.batches));
    expect(draw()).toEqual([[10, 20, 40], [30]]);
    expect(places()[1]).toBe(rocksAt);
    expect(asked).toEqual(["Tree.mdl", "Rock.mdl"]);
  });

  it("drops what is gone, and loads only what is new", async () => {
    const { layer: models, arrive, draw, asked } = layer();
    models.replace(batchesOf(trees));
    void models.load([0, 0]);
    await arrive("Tree.mdl");
    models.replace(batchesOf(rocks, models.batches));
    void models.load([0, 0]);
    expect(draw()).toEqual([]);
    await arrive("Rock.mdl");
    expect(draw()).toEqual([[30]]);
    expect(asked).toEqual(["Tree.mdl", "Rock.mdl"]);
  });

  it("draws a model that arrives after an edit where that has put its copies, and none that has gone", async () => {
    const { layer: models, arrive, draw } = layer();
    models.replace(batchesOf([...trees, ...rocks]));
    void models.load([0, 0]);
    models.replace(batchesOf([at("Tree.mdl", 1, 11)], models.batches));
    await arrive("Tree.mdl");
    await arrive("Rock.mdl");
    expect(draw()).toEqual([[11]]);
  });

  it("knows the batches that show nothing, with the things they have by now", async () => {
    const { layer: models, arrive, failed } = layer();
    models.replace(batchesOf([at("Nothing.mdl", 1, 10), ...rocks]));
    void models.load([0, 0]);
    await arrive("Nothing.mdl");
    expect(failed).toHaveBeenCalledTimes(1);
    const now = [at("Nothing.mdl", 1, 10), at("Nothing.mdl", 2, 20)];
    models.replace(batchesOf(now, models.batches));
    expect(models.bare.map(({ things }) => things)).toEqual([now]);
  });

  it("says how far a model reaches over the ground once it has loaded", async () => {
    const { layer: models, arrive } = layer();
    const [batch] = batchesOf(rocks);
    if (!batch) throw new Error("no batch");
    models.replace([batch]);
    void models.load([0, 0]);
    expect(models.groundReachOf(batch.key)).toBeNull();
    await arrive("Rock.mdl");
    expect(models.groundReachOf(batch.key)).toBe(100);
  });
});

/** A map's view from straight above that sees all of it, without a light of its own but where the eye is. */
const above = mat4.ortho(mat4.create(), -5000, 5000, -5000, 5000, -5000, 5000);
const seenFrom = (...eye: [number, number, number]) => ({ eye }) as unknown as Lighting;

/** A layer of a geoset by its picture's name; one named "Clear" shows nothing where it blends. */
const layerOf = (name: string, blend = 0, more: object = {}) => ({
  ...{ texture: { name }, blend, hd: null, pages: null, ...more },
});
const geosetOf = (layers: object[], more: object = {}) => {
  const positions = Float32Array.from([0, 0, 0, 100, 0, 0, 0, 0, 50]);
  const solid = !layers.some((layer) => "blend" in layer && layer.blend);
  return {
    ...{ solid, layers, positions, normals: positions, indices: [0, 1, 2], tangents: null },
    ...{ priority: 0, middle: [0, 0, 0], ...more },
  };
};
const modelOf = (change: object = {}) => {
  const animation = { frames: 1, poses: new Float32Array(), boneTexels: 0 };
  return { geosets: [], links: [], emitters: [], effects: false, animation, ...change };
};
const fire = { texture: { name: "Fire.blp" }, reach: 50, priority: 0, middle: [0, 0, 0] };

/** Things whose models, by their paths, are all there; what is drawn of them, and where along x its copies stand. */
async function shown(models: Record<string, object>, things: PlacedThing[]) {
  type OnCard = { model: { geosets: object[]; emitters: object[] } };
  const drawn: { what: { geoset?: object; emitter?: object }; layers: string[]; at: number[] }[] =
    [];
  const pass = () => {
    let standing: Standing | undefined;
    let sheet: FakeFloats | undefined;
    return {
      begin: (frame: ModelFrame) => {
        sheet = frame.sheet as unknown as FakeFloats;
      },
      use: (now: Standing) => {
        standing = now;
      },
      draw: (what: object, layers: unknown) => {
        if (!standing) throw new Error("Nothing is made ready.");
        const { first, room } = standing;
        drawn.push({
          what,
          layers: Array.isArray(layers)
            ? layers.map((each) => each?.layer.texture.name)
            : ["particles"],
          at: [...room.kept.slice(0, room.count)].map(
            (copy) => sheet?.texels[(first + copy) * 20 + 3] ?? Number.NaN,
          ),
        });
      },
    };
  };
  // As the store has it: one model on the card for a path and a pose, whoever asks.
  const stored = new Map<string, OnCard>();
  const store = {
    model: async (path: string) => {
      const model = models[path] as OnCard["model"] | undefined;
      const known = stored.get(path);
      if (!model || known) return known ?? null;
      const [geosets, emitters] = [model.geosets.map(() => ({})), model.emitters.map(() => ({}))];
      const made = { model, geosets, emitters };
      stored.set(path, made);
      return made;
    },
    send: () => null,
    texture: async ([path = ""]: string[]) => ({ path }),
    isClear: ({ path }: { path?: string }) => path?.startsWith("Clear") ?? false,
  };
  const kit = { store, geosets: pass(), particles: pass() } as unknown as ModelKit;
  const land = { terrain: {}, textures: {}, reach: 0 } as unknown as Land;
  const made = new ModelLayer(
    anyGl().gl,
    land,
    kit,
    () => {},
    () => {},
  );
  made.replace(thingBatches(things));
  await made.load([0, 0]);
  const draw = (part: Part, eye: Lighting = seenFrom(0, 0, 0)) => {
    drawn.length = 0;
    made.draw(above, eye, [part]);
    return [...drawn];
  };
  return { layer: made, key: made.batches[0]?.key ?? "", draw };
}

describe("what is drawn of the models", () => {
  it("has the particles of each batch of one model where its own copies stand", async () => {
    const { draw } = await shown({ "Fire.mdl": modelOf({ emitters: [fire] }) }, [
      footman({ number: 1, kind: "unit", model: "Fire.mdl", x: 10 }),
      footman({ number: 2, kind: "doodad", model: "Fire.mdl", x: 20 }),
    ]);
    for (const part of ["blended", "numbers"] as const)
      expect(draw(part).map((each) => each.at)).toEqual([[10], [20]]);
  });

  it("goes from the farthest to the nearest of what blends, though something was picked before", async () => {
    const sheet = (x: number) => geosetOf([layerOf("Sheet.blp", 2)], { middle: [x, 0, 0] });
    const ghost = modelOf({ geosets: [sheet(-50), sheet(50)] });
    const { draw } = await shown({ "Ghost.mdl": ghost }, [footman({ model: "Ghost.mdl", x: 500 })]);
    // The light that is picked by has no eye. The camera is in the east.
    draw("numbers");
    const order = draw("blended", seenFrom(2000, 0, 0)).map(({ what }) => what.geoset);
    expect(order).toEqual(
      ghost.geosets.map((_, at) => expect.objectContaining(sheet([-50, 50][at] ?? 0))),
    );
  });
});

describe("what a thing is picked by", () => {
  const picked = async (model: object) => {
    const { layer: models, draw } = await shown({ "Fire.mdl": model }, [
      footman({ model: "Fire.mdl" }),
    ]);
    return { layers: draw("numbers").flatMap(({ layers }) => layers), bare: models.bare.length };
  };

  it("is its particles where none of its geosets shows anything", async () => {
    const sheet = geosetOf([layerOf("Clear.blp", 2)]);
    const both = modelOf({ geosets: [sheet], emitters: [fire] });
    expect(await picked(both)).toEqual({ layers: ["particles"], bare: 0 });
    expect(await picked(modelOf({ geosets: [sheet] }))).toEqual({ layers: [], bare: 1 });
  });

  it("is its geosets that show, each by a layer that does", async () => {
    const geosets = [
      geosetOf([layerOf("Clear.blp", 2)]),
      geosetOf([layerOf("Clear.blp", 2), layerOf("Glow.blp", 3)]),
      geosetOf([layerOf("Glow.blp", 3), layerOf("Body.blp", 2)]),
    ];
    const { layers } = await picked(modelOf({ geosets, emitters: [fire] }));
    expect(layers).toEqual(["Glow.blp", "Body.blp"]);
  });

  it("is a layer whose first picture alone is clear", async () => {
    const pages = new Map([[1, { name: "Flame.blp" }]]);
    const source = { TextureID: 0 };
    const geosets = [geosetOf([layerOf("Clear.blp", 2, { pages, source })])];
    const loop = { from: 0, to: 1000, hold: null, globals: [], length: 1000 };
    expect(await picked(modelOf({ geosets, loop }))).toEqual({ layers: ["Clear.blp"], bare: 0 });
  });
});

describe("whether a model moves", () => {
  const Keys = [
    { Frame: 0, Vector: [0] },
    { Frame: 500, Vector: [1] },
  ];
  /** One that shows another texture every half a second, and dies for a moment without. */
  const screen = (dead: boolean) =>
    mapModel(
      {
        Sequences: [
          { Name: "Stand", Interval: [0, 1000] },
          { Name: "Death", Interval: [2000, 2000] },
        ],
        Textures: [{ Image: "One.blp" }, { Image: "Two.blp" }],
        Materials: [{ Layers: [{ FilterMode: 0, TextureID: { LineType: 0, Keys } }] }],
        Geosets: [
          {
            ...{ Vertices: new Float32Array(9), Normals: new Float32Array(9) },
            ...{ TVertices: [new Float32Array(6)], VertexGroup: new Uint8Array(3), Groups: [[0]] },
            ...{ Faces: new Uint16Array([0, 1, 2]), MaterialID: 0 },
          },
        ],
        GeosetAnims: [],
        Nodes: [{ ObjectId: 0, PivotPoint: [0, 0, 0] }],
      } as unknown as ParsedModel,
      dead ? "death" : [],
    );

  it("is so where only its texture is another every moment", async () => {
    const moves = async (model: object) =>
      (await shown({ "Screen.mdl": model }, [footman({ model: "Screen.mdl" })])).layer.moves(
        () => true,
      );
    expect(await moves(screen(false))).toBe(true);
    expect(await moves(screen(true))).toBe(false);
  });
});

describe("a model that brings another along", () => {
  const doors = modelOf({ geosets: [geosetOf([layerOf("Doors.blp")])] });
  const link = { path: "Doors.mdl", matrix: mat4.fromTranslation(mat4.create(), [0, 300, 0]) };

  it("has its body where that one stands, and reaches as far as that does from there", async () => {
    for (const own of [{}, { emitters: [fire] }]) {
      const models = { "Gate.mdl": modelOf({ ...own, links: [link] }), "Doors.mdl": doors };
      const { layer: made, key } = await shown(models, [footman({ model: "Gate.mdl" })]);
      expect(made.middleOf(key)?.[1]).toBeCloseTo(300);
      expect(made.groundReachOf(key)).toBeCloseTo(Math.hypot(100, 300));
    }
  });

  it("has the middle of its own body where it has one", async () => {
    const models = { "Gate.mdl": modelOf({ ...doors, links: [link] }), "Doors.mdl": doors };
    const { layer: made, key } = await shown(models, [footman({ model: "Gate.mdl" })]);
    expect(made.middleOf(key)?.[1]).toBeCloseTo(0);
    expect(made.groundReachOf(key)).toBeCloseTo(Math.hypot(100, 300));
  });
});

describe("ModelLayer.shape", () => {
  const trees = Array.from({ length: 4 }, (_, k) => at("Tree.mdl", k + 1, k * 10));
  /** A view in which each tree covers so much that they are crowded, or little. */
  const views = { crowded: { unit: 1, pixels: 100 }, free: { unit: 1, pixels: 1e6 } };
  const whole = {
    noDepth: false,
    overAll: false,
    twoSided: true,
    blend: 0,
    texture: { name: "Bark" },
    hd: null,
    pages: null,
  };

  async function forest(result: DepthTrial["result"]) {
    const { layer: models, arrive, draw, kit, clear, everything } = layer(whole);
    kit.trial.result = result;
    models.replace(thingBatches(trees));
    void models.load([0, 0]);
    await arrive("Tree.mdl");
    const shape = (view: keyof typeof views) =>
      models.shape(everything, { eye: [0, 0, 0] } as unknown as Lighting, () => true, views[view]);
    const ways = (finest: number) => {
      kit.ways.length = 0;
      draw(finest);
      return kit.ways;
    };
    return { shape, ways, clear, ahead: kit.ahead };
  }

  it("draws how far a crowd is ahead of it, which `draw` then goes by", async () => {
    const { shape, ways, ahead, clear } = await forest("same");
    const finest = shape("crowded");
    expect(finest).toBe(1);
    expect(ahead).toHaveLength(1);
    expect(clear).not.toHaveBeenCalled();
    expect(ways(finest)).toEqual(["drawn"]);
    expect(ways(0)).toEqual([null]);
  });

  it("does not where little covers another", async () => {
    const { shape, ahead } = await forest("same");
    expect(shape("free")).toBe(0);
    expect(ahead).toEqual([]);
  });

  it("tries first whether the card can go by it, and leaves nothing of that", async () => {
    const { shape, ways, ahead, clear } = await forest("untried");
    expect(shape("crowded")).toBe(0);
    expect(ahead).toHaveLength(1);
    expect(clear).toHaveBeenCalledOnce();
    expect(ways(0)).toEqual([null]);
  });

  it.each(["open", "other"] as const)("draws nothing ahead while that is %s", async (result) => {
    const { shape, ahead } = await forest(result);
    expect(shape("crowded")).toBe(0);
    expect(ahead).toEqual([]);
  });
});
