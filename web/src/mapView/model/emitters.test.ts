import { describe, expect, it } from "vitest";
import { type Loop, momentIn } from "./animation.ts";
import {
  birthsOf,
  emittedReach,
  emittersOf,
  given,
  longestFor,
  type ParsedEmitter,
} from "./emitters.ts";
import { blends } from "./layers.ts";
import type { Moment, Track } from "./tracks.ts";

const loop: Loop = { from: 1000, to: 3000, hold: null, globals: [500], length: 2000 };

const keyed = (...keys: [number, number][]): Track => ({
  LineType: 0,
  Keys: keys.map(([Frame, value]) => ({ Frame, Vector: [value] })),
});

/** An emitter of ten particles a second (nine in the game) that live a second, but for what `change` says. */
const emitter = (change: Partial<ParsedEmitter> = {}): ParsedEmitter => ({
  ObjectId: 0,
  PivotPoint: [0, 0, 50],
  LifeSpan: 1,
  EmissionRate: 10,
  Speed: 100,
  Variation: 0.5,
  Latitude: 90,
  Gravity: 8,
  Width: 6,
  Length: 8,
  FilterMode: 1,
  FrameFlags: 1,
  TextureID: 0,
  Alpha: [255, 51, 0],
  ParticleScaling: [10, 20, 5],
  ...change,
});

describe("birthsOf", () => {
  it("has the particles of an even flow come evenly, as many a round as live at once", () => {
    const { births, round } = birthsOf(emitter(), loop, 2);
    expect(births).toHaveLength(9);
    expect(births[1]).toBeCloseTo(1 / 9, 5);
    expect(round).toBeCloseTo(1, 5);
    expect(birthsOf(emitter({ EmissionRate: 0.5 }), loop, 2).births).toHaveLength(1);
    expect(birthsOf(emitter({ EmissionRate: 0 }), loop, 2).births).toHaveLength(0);
  });

  it("follows a rate or a visibility that changes over the loop", () => {
    // Only in the second of the loop's two seconds.
    const { births, round } = birthsOf(
      emitter({ Visibility: keyed([1000, 0], [2000, 1]) }),
      loop,
      2,
    );
    expect(round).toBe(2);
    expect(births).toHaveLength(9);
    expect(Math.min(...births)).toBeGreaterThanOrEqual(1);
    expect(
      birthsOf(emitter({ EmissionRate: keyed([1000, 0], [2000, 0]) }), loop, 2).births,
    ).toEqual(new Float32Array());
  });

  it("is worked out in no more steps for a sequence that lasts for days by mistake", () => {
    const length = 100_000_000;
    const day: Loop = { from: 0, to: length, hold: null, globals: [], length };
    const rate = keyed([0, 10], [length, 50]);
    const { Keys } = rate;
    let asked = 0;
    const get = () => {
      asked++;
      return Keys;
    };
    Object.defineProperty(rate, "Keys", { get });
    expect(birthsOf(emitter({ EmissionRate: rate }), day, 100_000).births).not.toHaveLength(0);
    expect(asked).toBeLessThan(100_000);
  });

  it("goes round only once its longest lived particles are gone", () => {
    const { births, round } = birthsOf(
      emitter({ LifeSpan: 5, Visibility: keyed([1000, 0], [2000, 1]) }),
      loop,
      2,
    );
    expect(round).toBe(6);
    expect(births).toHaveLength(27);
  });

  it("gives all at once at each of its rate's keys when it squirts", () => {
    const squirt = emitter({ Squirt: true, EmissionRate: keyed([1000, 0], [1500, 4], [2000, 0]) });
    const { births } = birthsOf(squirt, loop, 2);
    expect(births).toHaveLength(4);
    for (const birth of births) expect(birth).toBeCloseTo(0.5, 1);
    const global: Track = { ...keyed([0, 0], [250, 2]), GlobalSeqId: 0 };
    expect(birthsOf(emitter({ Squirt: true, EmissionRate: global }), loop, 2).births).toHaveLength(
      8,
    );
  });

  it.each([500, 505, 520])("gives a burst that lasts a millisecond, at %i", (at) => {
    const EmissionRate = keyed([1000, 0], [1000 + at, 20], [1001 + at, 0]);
    const { births } = birthsOf(emitter({ Squirt: true, EmissionRate }), loop, 2);
    expect([...births]).toEqual(new Array(20).fill(expect.closeTo(at / 1000, 5)));
    // None while it does not show.
    const Visibility = keyed([1000, 1], [1000 + at, 0]);
    const hidden = birthsOf(emitter({ Squirt: true, EmissionRate, Visibility }), loop, 2);
    expect(hidden.births).toHaveLength(0);
  });

  it("gives a burst each time its stand comes round", () => {
    const squirt = emitter({ Squirt: true, EmissionRate: keyed([1500, 20]) });
    expect(birthsOf(squirt, loop, 2).births).toHaveLength(20);
    const { births } = birthsOf(squirt, { ...loop, length: 6000 }, 6);
    expect(births).toHaveLength(60);
    expect([births[0], births[20], births[40]]).toEqual(
      [0.5, 2.5, 4.5].map((at) => expect.closeTo(at, 1)),
    );
  });

  it("has a round for each particle's whole life, however many there would be at once", () => {
    const { births, round } = birthsOf(emitter({ EmissionRate: 1000, LifeSpan: 3 }), loop, 2);
    expect(births).toHaveLength(1024);
    expect(round).toBeCloseTo(3);
  });

  it("gives less all through its round where that would have too many", () => {
    const long = { from: 0, to: 15000, hold: null, globals: [], length: 15000 };
    const smoke = birthsOf(emitter({ EmissionRate: keyed([0, 100], [7000, 120]) }), long, 15);
    expect(smoke.round).toBe(15);
    expect(smoke.births.length).toBeLessThanOrEqual(1024);
    const gaps = Array.from(smoke.births.slice(1), (at, i) => at - (smoke.births[i] ?? 0));
    expect(Math.max(...gaps)).toBeLessThan(0.03);
    expect(Math.min(...gaps)).toBeGreaterThanOrEqual(0);
    expect(smoke.births.at(-1)).toBeGreaterThan(14.9);
    // Neither one that lives for days nor one of any rate takes long.
    const lasting = { EmissionRate: keyed([1000, 0], [2000, 1e9]), LifeSpan: 1e6 };
    expect(birthsOf(emitter(lasting), loop, 2).births).toHaveLength(1024);
    expect(birthsOf(emitter({ ...lasting, Squirt: true }), loop, 2).births).toHaveLength(1024);
  });
});

describe("longestFor", () => {
  it("is as long as one can go on in one round that does not always give as many", () => {
    const start = momentIn(loop, 0);
    const even = emitter({ EmissionRate: 1000 });
    expect(longestFor([even], start)).toBe(Number.POSITIVE_INFINITY);
    const rising = (most: number) => emitter({ EmissionRate: keyed([1000, 0], [2000, most]) });
    const longest = longestFor([rising(10), even, rising(100)], start);
    expect(longest).toBeCloseTo(1_024_000 / (100 * given), 6);
  });
});

describe("emittersOf", () => {
  const model = (...emitters: ParsedEmitter[]) => ({
    ParticleEmitters2: emitters,
    Textures: [{ Image: "Textures\\Clouds8x8.blp", Flags: 0 }],
    Nodes: [{ ObjectId: 0, PivotPoint: [0, 0, 50], Translation: undefined }],
  });
  type Look = { at: (moment: Moment) => number[] };
  const read = (change: Partial<ParsedEmitter> = {}) => {
    const looks: Look[] = [];
    const found = emittersOf(model(emitter(change)), loop, 2, (look) => looks.push(look) * 5);
    return { found, looks };
  };

  it("reads how particles look over their lives", () => {
    const { found } = read({
      Rows: 8,
      Columns: 4,
      LifeSpanUVAnim: [0, 15, 1],
      DecayUVAnim: [16, 31, 2],
      Flags: 0x8000 | 0x100000,
      SegmentColor: [
        [1, 0, 0],
        [0, 1, 0],
        [0, 0, 1],
      ],
    });
    expect(found).toHaveLength(1);
    expect(found[0]).toMatchObject({
      texture: { name: "Textures\\Clouds8x8.blp" },
      blend: blends.add,
      unshaded: true,
      flat: true,
      line: false,
      follows: false,
      head: true,
      tail: false,
      grid: [4, 8],
      pages: [0, 15, 1, 16, 31, 2, 0, 0, 0, 0, 0, 0],
      sizes: [10, 20, 5],
      colors: [1, 0, 0, 1, 0, 1, 0, 0.2, 0, 0, 1, 0],
      look: 5,
    });
  });

  it("knows its way of blending by the emitters' own numbers", () => {
    expect([0, 1, 2, 3, 4].map((FilterMode) => read({ FilterMode }).found[0]?.blend)).toEqual([
      blends.blend,
      blends.add,
      blends.modulate,
      blends.modulate2x,
      blends.key,
    ]);
  });

  it("keeps where it stands and what it gives, its latitude in radians", () => {
    const { looks } = read();
    const look =
      looks[0]?.at({ from: 1000, to: 3000, at: 1000, held: false, globals: [], time: 0 }) ?? [];
    expect(look).toHaveLength(20);
    expect(look.slice(0, 12)).toEqual([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 50]);
    expect(look.slice(12, 18)).toEqual([6, 8, 100, Math.PI / 2, 0.5, 8]);
  });

  describe("emittedReach", () => {
    const [plain] = emittersOf(model(emitter()), loop, 2, () => 1);
    if (!plain) throw new Error("no emitter");
    /** Its look at a moment, after another's of one texel. */
    const row = ({ scale = 1, x = 0, speed = 100 } = {}) => [
      ...[9, 9, 9, 9],
      ...[scale, 0, 0, x, 0, scale, 0, 0, 0, 0, scale, 50],
      ...[6, 8, speed, 0, 0.5, 8, 0, 0],
    ];
    const reach = (change: Partial<typeof plain>, ...rows: number[][]) =>
      emittedReach({ ...plain, ...change }, { values: Float32Array.from(rows.flat()), looks: 6 });

    it("is as far as a particle gets, and its size", () => {
      // 50 up, 5 aside, 150 at the fastest, 4 down by its gravity and its size.
      expect(reach({}, row())).toBeCloseTo(50 + 5 + 150 + 4 + 30, 5);
    });

    it("counts the bone and the speed at the moment that takes it farthest", () => {
      expect(reach({}, row(), row({ scale: 5 }))).toBeCloseTo(50 + 5 * 189, 3);
      expect(reach({}, row(), row({ x: 2000 }), row())).toBeGreaterThan(2189);
      expect(reach({}, row({ speed: 0 }), row({ speed: 400 }))).toBeCloseTo(50 + 5 + 600 + 34, 3);
    });

    it("counts a trail that lies behind where it starts, and how high over its place an effect does", () => {
      expect(reach({ tail: true, tailLength: 3 }, row())).toBeCloseTo(50 + 5 + 450 + 34, 3);
      const effect = { team: false, upright: true, rise: 70, over: 0, beneath: false };
      expect(reach({ effect }, row({ scale: 2 }))).toBeCloseTo(50 + 2 * (189 + 70), 3);
    });
  });

  it("goes by its model's loop only where what it gives changes with that", () => {
    expect(read().found[0]?.apart).toBe(true);
    const seldom = read({ Visibility: keyed([1000, 0], [2000, 1]) });
    expect(seldom.found[0]?.apart).toBe(false);
  });

  it("has its turn by where its file has it, however it moves", () => {
    const Translation = { LineType: 0, Keys: [{ Frame: 1000, Vector: [0, 0, 100] }] };
    const moved = {
      ...model(emitter()),
      Nodes: [{ ObjectId: 0, PivotPoint: [0, 0, 50], Translation }],
    };
    const looks: Look[] = [];
    const [found] = emittersOf(moved, loop, 2, (look) => looks.push(look));
    const moment = { from: 1000, to: 3000, at: 1000, held: false, globals: [], time: 0 };
    expect(looks[0]?.at(moment)[11]).toBe(150);
    expect(found?.middle).toEqual([0, 0, 50]);
  });

  it("leaves out one that gives nothing in the loop, or nothing to see", () => {
    expect(read({ EmissionRate: 0 }).found).toEqual([]);
    expect(read({ ParticleScaling: [0, 0, 0] }).found).toEqual([]);
    expect(read({ Alpha: [0, 0, 0] }).found).toEqual([]);
    expect(read({ TextureID: 7 }).found).toEqual([]);
  });

  it("takes a team's glow for its texture where it asks for one", () => {
    expect(read({ ReplaceableId: 2 }).found[0]?.texture.name).toBe(2);
  });
});
