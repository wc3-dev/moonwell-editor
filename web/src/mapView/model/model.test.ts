import { describe, expect, it } from "vitest";
import { blends } from "./layers.ts";
import type { ParsedModel } from "./mdx.ts";
import { mapModel, modelOf, pageAt } from "./model.ts";
import type { ModelNode } from "./nodes.ts";
import type { Track } from "./tracks.ts";

const track = (...keys: [number, number[]][]): Track => ({
  LineType: 1,
  Keys: keys.map(([Frame, Vector]) => ({ Frame, Vector })),
});

const triangle = {
  Vertices: new Float32Array([0, 0, 0, 1, 0, 0, 0, 1, 0]),
  Normals: new Float32Array([0, 0, 1, 0, 0, 1, 0, 0, 1]),
  TVertices: [new Float32Array([0, 0, 1, 0, 0, 1])],
  VertexGroup: new Uint8Array([0, 0, 0]),
  Groups: [[0]],
  Faces: new Uint16Array([0, 1, 2]),
  MaterialID: 0,
};

const bone = (more: Partial<ModelNode> = {}): ModelNode => ({
  ObjectId: 0,
  PivotPoint: [0, 0, 0],
  ...more,
});

/** A model of one triangle with a solid texture, standing for a second, but for what `change` says. */
function parsed(change: Partial<ParsedModel> = {}): ParsedModel {
  return {
    Sequences: [
      { Name: "Death", Interval: [2000, 3000] },
      { Name: "Stand", Interval: [0, 1000] },
    ],
    GlobalSequences: [],
    Textures: [{ Image: "Textures\\Footman.blp" }, { ReplaceableId: 1 }],
    Materials: [{ PriorityPlane: 3, Layers: [{ FilterMode: 0, TextureID: 0 }] }],
    Geosets: [triangle],
    GeosetAnims: [],
    Nodes: [bone()],
    ...change,
  };
}

const layered = (...Layers: object[]) => parsed({ Materials: [{ Layers }] });

const alpha = (Alpha: unknown, Color: unknown = null, Flags = 0) =>
  parsed({ GeosetAnims: [{ GeosetId: 0, Alpha, Color, Flags }] });

/** The four numbers of a model's look. */
const lookOf = (model: ReturnType<typeof mapModel>, look = 0) =>
  Array.from(model.animation.values.subarray(look * 4, look * 4 + 4));

describe("mapModel", () => {
  it("keeps a geoset with its material's layers, in order", () => {
    const { geosets } = mapModel(
      layered({ FilterMode: 0, TextureID: 1 }, { FilterMode: 2, TextureID: 0 }),
    );
    expect(geosets).toHaveLength(1);
    expect(geosets[0]?.solid).toBe(true);
    expect(geosets[0]?.layers.map(({ texture, blend }) => [texture.name, blend])).toEqual([
      [1, blends.none],
      ["Textures\\Footman.blp", blends.blend],
    ]);
    expect(mapModel(parsed()).geosets[0]?.priority).toBe(3);
  });

  it("has a geoset's middle by the extents its file gives it", () => {
    const sized = { ...triangle, MinimumExtent: [-10, 0, 0], MaximumExtent: [30, 0, 40] };
    expect(mapModel(parsed({ Geosets: [sized] })).geosets[0]?.middle).toEqual([10, 0, 20]);
    expect(mapModel(parsed()).geosets[0]?.middle).toEqual([0, 0, 0]);
  });

  it("counts what blends, and what its pose never shows whole, as not solid", () => {
    expect(mapModel(layered({ FilterMode: 3, TextureID: 0 })).geosets[0]?.solid).toBe(false);
    expect(mapModel(layered({ FilterMode: 1, TextureID: 0 })).geosets[0]?.solid).toBe(true);
    expect(mapModel(alpha(0.6)).geosets[0]?.solid).toBe(false);
  });

  it("reads a plain colour red first, and one with keys blue first", () => {
    expect(lookOf(mapModel(alpha(1, [1, 0.5, 0], 2)))).toEqual([1, 0.5, 0, 1]);
    const red = track([0, [0, 0.5, 1]], [1000, [0, 0.5, 1]]);
    expect(lookOf(mapModel(alpha(1, red, 2)))).toEqual([1, 0.5, 0, 1]);
  });

  it("leaves out a geoset and a layer that no frame of its pose shows (a tree's stump and lumber)", () => {
    expect(mapModel(alpha(0)).geosets).toEqual([]);
    const falls = track([0, [0]], [1000, [0]], [2000, [0]], [3000, [1]]);
    expect(mapModel(alpha(falls)).geosets).toEqual([]);
    expect(mapModel(alpha(falls), "death").geosets).toHaveLength(1);
    const hidden = layered(
      { FilterMode: 0, TextureID: 0 },
      { FilterMode: 3, TextureID: 0, Alpha: 0 },
    );
    expect(mapModel(hidden).geosets[0]?.layers).toHaveLength(1);
  });

  it("leaves out the geosets of the less detailed levels", () => {
    const { geosets } = mapModel(
      parsed({ Geosets: [triangle, { ...triangle, LevelOfDetail: 1 }] }),
    );
    expect(geosets).toHaveLength(1);
  });

  it("gives a geoset its colour and its alpha", () => {
    expect(lookOf(mapModel(alpha(1, [1, 0.25, 0], 2)))).toEqual([1, 0.25, 0, 1]);
    // Without its flag it has none.
    expect(lookOf(mapModel(alpha(1, [1, 0.25, 0], 0)))).toEqual([1, 1, 1, 1]);
  });

  it("gives a layer its alpha, its glow and its edges' strength, and how its texture moves", () => {
    const layer = {
      FilterMode: 0,
      TextureID: 0,
      Alpha: 0.5,
      EmissiveGain: 2,
      FresnelOpacity: 0.25,
    };
    const half = Math.SQRT1_2;
    const model = mapModel({
      ...layered({ ...layer, TVertexAnimId: 0 }),
      TextureAnims: [
        { Translation: track([0, [0.25, 0, 0]]), Rotation: track([0, [0, 0, half, half]]) },
      ],
    });
    const look = model.geosets[0]?.layers[0]?.look ?? 0;
    expect(lookOf(model, look)).toEqual([0.5, 2, 0.25, 0]);
    // Moved a quarter across, then turned a quarter about the texture's middle: (.5, .5) goes to (.5, .75).
    const at = (row: number, u: number, v: number) => {
      const [a = 0, b = 0, c = 0] = lookOf(model, look + 1 + row);
      return a * u + b * v + c;
    };
    expect(at(0, 0.5, 0.5)).toBeCloseTo(0.5, 6);
    expect(at(1, 0.5, 0.5)).toBeCloseTo(0.75, 6);
  });

  it("keeps a layer's textures that follow one another, and tells the one it shows", () => {
    const TextureID = { ...track([0, [0]], [500, [2]]), LineType: 0 };
    const model = mapModel({
      ...layered({ FilterMode: 0, TextureID }),
      Textures: [{ Image: "A00.blp" }, { ReplaceableId: 1 }, { Image: "A01.blp" }],
    });
    const layer = model.geosets[0]?.layers[0];
    if (!layer) throw new Error("no layer");
    expect(pageAt(layer, model.loop, 200).name).toBe("A00.blp");
    expect(pageAt(layer, model.loop, 1700).name).toBe("A01.blp");
    expect(mapModel(parsed()).geosets[0]?.layers[0]?.pages).toBeNull();
  });

  it("stores a model that keeps still as it stands, so the card need not move it", () => {
    const turned = track([0, [0, 0, Math.SQRT1_2, Math.SQRT1_2]]);
    const model = mapModel(
      parsed({ Nodes: [bone({ Translation: track([0, [10, 0, 0]]), Rotation: turned })] }),
    );
    expect(model.animation).toMatchObject({ frames: 1, bones: 0 });
    const positions = Array.from(model.geosets[0]?.positions ?? [], (part) => Math.round(part));
    expect(positions).toEqual([10, 0, 0, 10, 1, 0, 9, 0, 0]);
    expect(Array.from(model.geosets[0]?.normals.subarray(0, 3) ?? [])).toEqual([0, 0, 1]);
  });

  it("keeps one that moves in the pose of its file, with its bones' poses", () => {
    const swings = track([0, [0, 0, 0]], [1000, [10, 0, 0]]);
    const { animation, geosets } = mapModel(parsed({ Nodes: [bone({ Translation: swings })] }));
    expect(animation).toMatchObject({ frames: 30, poseFrames: 30, bones: 1, boneTexels: 3 });
    expect(Array.from(geosets[0]?.positions.subarray(0, 3) ?? [])).toEqual([0, 0, 0]);
  });

  it("keeps the bones of one that faces the camera, though it keeps still", () => {
    const { animation } = mapModel(parsed({ Nodes: [bone({ Flags: 8, PivotPoint: [5, 0, 0] })] }));
    expect(animation).toMatchObject({ frames: 1, bones: 1, boneTexels: 4 });
    expect(Array.from(animation.poses.subarray(12, 16))).toEqual([5, 0, 0, 1]);
  });

  it("lies dead as its Death ends, and stands where it has none", () => {
    const falls = track([0, [0, 0, 0]], [2000, [0, 0, 0]], [3000, [0, 0, -50]]);
    const dead = mapModel(parsed({ Nodes: [bone({ Translation: falls })] }), "death");
    expect(dead.animation.frames).toBe(1);
    expect(dead.geosets[0]?.positions[2]).toBe(-50);
    const Sequences = [{ Name: "Stand", Interval: [0, 1000] }];
    const stands = mapModel(parsed({ Sequences, Nodes: [bone({ Translation: falls })] }), "death");
    expect(stands.geosets[0]?.positions[2]).toBe(0);
  });

  it("keeps still as its Stand starts where only that is asked for (a dead gate's broken doors)", () => {
    const opens = track([0, [0, 0, 0]], [1000, [0, 0, 50]]);
    const doors = mapModel(parsed({ Nodes: [bone({ Translation: opens })] }), "still");
    expect(doors.loop.hold).toBe(0);
    expect(doors.animation.frames).toBe(1);
    expect(doors.geosets[0]?.positions[2]).toBe(0);
  });

  it("stays as it ends in a Stand that builds it up from nothing (a bridge)", () => {
    const rises = track([0, [0]], [300, [1]], [1000, [1]]);
    const model = (once: boolean, from: unknown = rises) => {
      const { Sequences } = parsed();
      const stand = Sequences.map((sequence) => ({ ...sequence, NonLooping: once }));
      return mapModel({ ...alpha(from), Sequences: stand });
    };
    expect(model(true).loop.hold).toBe(1000);
    expect(model(true).animation.frames).toBe(1);
    expect(model(true).geosets[0]?.solid).toBe(true);
    expect(model(false).loop.hold).toBeNull();
    expect(model(true, track([0, [0.5]], [1000, [1]])).loop.hold).toBeNull();
    // One that shows nothing as it ends either (dust, its particles alone) goes on.
    expect(model(true, track([0, [0]], [500, [1]], [1000, [0]])).loop.hold).toBeNull();
  });

  it("brings along the models its attachments name while they show (a dead gate's broken doors)", () => {
    const doors = "Doodads\\Gate\\GateDeath.mdl";
    const Attachments = [
      { ObjectId: 1, Path: doors, Visibility: track([0, [0]], [1000, [0]], [2000, [1]]) },
      { ObjectId: 1, Path: "" },
    ];
    const Nodes = [
      bone(),
      {
        ObjectId: 1,
        PivotPoint: [0, 0, 5],
        Translation: track([2000, [3, 0, 0]], [3000, [3, 0, 0]]),
      },
    ];
    const gate = parsed({ Attachments, Nodes });
    expect(mapModel(gate).links).toEqual([]);
    const [link] = mapModel(gate, "death").links;
    expect(link?.path).toBe(doors);
    expect(Array.from(link?.matrix ?? []).slice(12)).toEqual([3, 0, 5, 1]);
  });

  it("stands in the animation with the words asked for", () => {
    const Sequences = [
      { Name: "Stand", Interval: [0, 1000] },
      { Name: "Stand Upgrade First", Interval: [2000, 3000] },
    ];
    expect(mapModel(parsed({ Sequences }), ["upgrade", "first"]).loop.from).toBe(2000);
    expect(mapModel(parsed({ Sequences })).loop.from).toBe(0);
  });

  it("stands in its bind pose without sequences", () => {
    const model = mapModel(parsed({ Sequences: [] }));
    expect(model.geosets).toHaveLength(1);
    expect(model.animation.frames).toBe(1);
  });
});

describe("an animation asked for by its number", () => {
  it("goes round, also where a thing would lie dead in it or keep still at its end", () => {
    const moves = parsed({
      Nodes: [bone({ Translation: track([2000, [0, 0, 0]], [3000, [10, 0, 0]]) })],
    });
    expect(mapModel(moves, "death").loop.hold).toBe(3000);
    const chosen = mapModel(moves, 0);
    expect(chosen.loop).toMatchObject({ from: 2000, to: 3000, hold: null });
    expect(chosen.animation.frames).toBe(30);
  });
});

describe("an animation asked for by another file's name for it", () => {
  it("is this one's of that name, and its Stand where it has none", () => {
    expect(mapModel(parsed(), { name: "Death" }).loop).toMatchObject({ from: 2000, hold: null });
    expect(mapModel(parsed(), { name: "Birth" }).loop.from).toBe(0);
  });
});

describe("a loop longer than four seconds", () => {
  const Sequences = [{ Name: "Stand", Interval: [0, 10000] }];
  /** How far along a texture has moved that does so by its width in a round of so long, as the card has it (gl/posed.ts). */
  const flowing = (round: number, more: Partial<ParsedModel> = {}) => {
    const Translation = { ...track([0, [0, 0, 0]], [round, [1, 0, 0]]) };
    const { animation } = mapModel({
      ...layered({ FilterMode: 0, TextureID: 0, TVertexAnimId: 0 }),
      TextureAnims: [
        { Translation: more.GlobalSequences ? { ...Translation, GlobalSeqId: 0 } : Translation },
      ],
      Sequences,
      // Its body moves by its own sequence.
      Nodes: [bone({ Translation: track([0, [0, 0, 0]], [5000, [9, 0, 0]], [10000, [0, 0, 0]]) })],
      ...more,
    });
    const { frames, rate, stride, looks, values } = animation;
    const of = (row: number) => values[(row * looks + 2) * 4 + 2] ?? Number.NaN;
    return (seconds: number) => {
      const at = seconds * rate;
      const row = (Math.floor(at) % frames) * stride;
      return of(row) * (1 - (at % 1)) + of(row + 1) * (at % 1);
    };
  };

  it("does not run back to its start before it ends", () => {
    const moved = flowing(10000);
    for (const seconds of [0, 4.99, 9.9, 9.95, 9.99])
      expect(moved(seconds)).toBeCloseTo(seconds / 10, 3);
    expect(moved(10.01)).toBeCloseTo(0.001, 3);
  });

  it("nor where a global sequence comes round within it", () => {
    const moved = flowing(2500, { GlobalSequences: [2500] });
    for (const seconds of [2.4, 2.45, 2.49, 4.99, 9.99])
      expect(moved(seconds)).toBeCloseTo((seconds % 2.5) / 2.5, 3);
    // One that comes round between two frames waits at its end until the next.
    const uneven = flowing(3300, {
      GlobalSequences: [3300],
      Sequences: [{ Name: "Stand", Interval: [0, 5000] }],
    });
    let before = 0;
    for (let seconds = 0; seconds < 10; seconds += 0.01) {
      const now = uneven(seconds);
      // It goes on or starts anew.
      expect(now > before - 1e-6 || now < 0.06).toBe(true);
      before = now;
    }
  });
});

it("is none of a file that is not a model", () => {
  expect(modelOf(new Uint8Array([1, 2, 3, 4, 5, 6, 7, 8]))).toBeNull();
});

describe("a model's emitters", () => {
  const gives = (change: object = {}) => ({
    ObjectId: 1,
    Parent: 0,
    PivotPoint: [0, 0, 20],
    LifeSpan: 0.5,
    EmissionRate: 20,
    FilterMode: 1,
    TextureID: 0,
    ParticleScaling: [5, 5, 5],
    ...change,
  });
  const smoking = (change: object = {}, more: Partial<ParsedModel> = {}) =>
    parsed({
      Nodes: [bone(), bone({ ObjectId: 1, Parent: 0 })],
      ParticleEmitters2: [gives(change)],
      ...more,
    });

  it("go with a model that draws nothing else", () => {
    const model = mapModel(smoking({}, { Geosets: [] }));
    expect(model.geosets).toEqual([]);
    expect(model.emitters).toHaveLength(1);
    expect(model.animation.frames).toBe(1);
  });

  it("keep where they stand at each frame, after the geosets' looks", () => {
    const Translation = track([0, [0, 0, 0]], [1000, [30, 0, 0]]);
    const { emitters, animation, geosets } = mapModel(
      smoking({}, { Nodes: [bone({ Translation }), bone({ ObjectId: 1, Parent: 0 })] }),
    );
    expect(animation.frames).toBe(30);
    expect(emitters[0]?.middle).toEqual([0, 0, 20]);
    const look = emitters[0]?.look ?? 0;
    expect(look).toBe((geosets[0]?.layers[0]?.look ?? 0) + 3);
    const texels = animation.looks;
    const x = (frame: number) => animation.values[(frame * texels + look) * 4 + 3];
    expect(x(0)).toBeCloseTo(0, 5);
    expect(x(15)).toBeCloseTo(15, 4);
  });

  it("play the loop their rate goes by", () => {
    const EmissionRate = track([0, [0]], [500, [40]], [1000, [0]]);
    const { emitters, loop } = mapModel(smoking({ EmissionRate }));
    expect(loop.length).toBe(1000);
    expect(emitters[0]?.round).toBeCloseTo(1, 5);
    // Half of forty a second for a second, nine tenths of it given.
    expect(emitters[0]?.births.length).toBe(18);
  });

  it("are left out when the pose gives off nothing", () => {
    const Visibility = track([0, [0]], [2000, [1]], [3000, [1]]);
    expect(mapModel(smoking({ Visibility })).emitters).toEqual([]);
    expect(mapModel(smoking({ Visibility }), "death").emitters).toHaveLength(1);
  });

  it("come now and then where a model of nothing else has them only in a rarer stand (the shoreline's splash)", () => {
    const Sequences = [
      { Name: "Stand 2", Interval: [3600, 5900], Rarity: 0 },
      { Name: "Stand 3", Interval: [14600, 18400], Rarity: 3 },
      { Name: "Death", Interval: [20000, 21000], Rarity: 3 },
    ];
    const Visibility = track([3600, [0]], [14600, [0]], [15400, [1]], [15600, [0]], [20000, [1]]);
    const shore = {
      Sequences,
      Geosets: [],
      ParticleEmitters2: [gives(), gives({ Visibility: { ...Visibility, LineType: 0 } })],
    };
    const { emitters } = mapModel(parsed(shore));
    expect(emitters).toHaveLength(2);
    const [foam, splash] = emitters;
    expect(foam?.chance).toBe(1);
    // A round of the splash is all of its stand; it comes in it once, for a fifth of a second.
    expect(splash?.round).toBeCloseTo(3.8);
    expect(splash?.births[0]).toBeGreaterThanOrEqual(0.8);
    expect(splash?.births.at(-1)).toBeLessThanOrEqual(1);
    expect(splash?.chance).toBeGreaterThan(0.05);
    expect(splash?.chance).toBeLessThan(0.3);
    expect(splash?.apart).toBe(true);
    // One that shows something else keeps to the stand it plays.
    expect(mapModel(parsed({ ...shore, Geosets: [triangle] })).emitters).toHaveLength(1);
  });

  it("give off nothing more once their pose has ended, but what they always do", () => {
    const EmissionRate = track([2000, [40]], [3000, [0]]);
    expect(mapModel(smoking({ EmissionRate }), "death").emitters).toEqual([]);
    expect(mapModel(smoking({ EmissionRate, Squirt: true }), "death").emitters).toEqual([]);
    expect(mapModel(smoking({ Squirt: true }), "death").emitters).toEqual([]);
    expect(mapModel(smoking(), "death").emitters).toHaveLength(1);
  });
});
