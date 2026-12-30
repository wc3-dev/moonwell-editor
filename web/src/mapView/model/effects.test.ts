import { describe, expect, it } from "vitest";
import { type ParsedEffect, showsIn, withEffects } from "./effects.ts";
import type { ParsedModel } from "./mdx.ts";
import type { Moment } from "./tracks.ts";

const model = (...effects: Partial<ParsedEffect>[]): ParsedModel => ({
  Sequences: [],
  Textures: [{ Image: "Textures\\Own.blp" }],
  Materials: [],
  Geosets: [],
  GeosetAnims: [],
  Nodes: [],
  ParticleEmitters2: [{ ObjectId: 9 }],
  ParticleEmitterPopcorns: effects.map((effect, index) => ({
    ObjectId: index,
    PivotPoint: [1, 2, 60],
    ...effect,
  })),
});

const brazier = "SharedFX/Fire_Brazier/Fire_Brazier.pkfx";
/** A sequence's name, and the moment it starts at. */
type Start = [name: string, moment: Moment];
const starting = (name: string, from: number, to: number): Start => [
  name,
  { from, to, at: from, held: false, globals: [900], time: 0 },
];
const stand = starting("Stand", 1000, 3000);
const death = starting("Death", 3033, 5000);

describe("showsIn", () => {
  it("follows what an effect says of Always, and of the sequence by its name", () => {
    expect(showsIn("Always=on, Death=off", "Stand 1")).toBe(true);
    expect(showsIn("Always=on, Death=off", "Death")).toBe(false);
    expect(showsIn("Always=Off,Stand=On", "Stand 1")).toBe(true);
    expect(showsIn("Always=off", "Stand")).toBe(false);
  });

  it("minds only names whose words all are the sequence's, and of those the one with most", () => {
    expect(showsIn("Always=Off,Stand Work=On", "Stand 1")).toBe(false);
    expect(showsIn("Always=Off,Stand Work=On", "Stand Work")).toBe(true);
    expect(showsIn("Stand=on, Stand 2=off, Always=off", "Stand - 2")).toBe(false);
    expect(showsIn("Stand=on, Stand 2=off, Always=off", "Stand - 1")).toBe(true);
  });

  it("has an effect show that says nothing of it", () => {
    expect(showsIn(undefined, "Stand")).toBe(true);
    expect(showsIn("Death=off", "Stand")).toBe(true);
  });
});

describe("withEffects", () => {
  it("puts a known effect's particles where the effect is, by whatever folder its file is in", () => {
    const {
      ParticleEmitters2 = [],
      ParticleEmitterPopcorns,
      Textures,
    } = withEffects(model({ Path: "Some\\Folder\\FIRE_BRAZIER.pkfx" }), ...stand);
    const [own, first] = ParticleEmitters2;
    expect(own?.ObjectId).toBe(9);
    expect(ParticleEmitters2.length).toBeGreaterThan(2);
    expect(first?.ObjectId).toBe(0);
    expect(Array.from(first?.PivotPoint ?? []).slice(0, 2)).toEqual([1, 2]);
    expect(first?.PivotPoint?.[2]).toBe(60);
    // Its textures come after the model's own, each once.
    expect(Textures[0]?.Image).toBe("Textures\\Own.blp");
    expect(Textures[first?.TextureID ?? 0]?.Image).toMatch(/^Textures\/FX\//);
    expect(new Set(Textures.map(({ Image }) => Image)).size).toBe(Textures.length);
    expect(ParticleEmitterPopcorns).toEqual([]);
  });

  it("lets smoke cover what is behind it, and has light round a thing shine from behind the thing", () => {
    const emittersOf = (path: string) =>
      withEffects(model({ Path: path }), ...stand).ParticleEmitters2?.slice(1) ?? [];
    expect(emittersOf("SharedFX/Building_Smoke_Small.pkfx").map((each) => each.FilterMode)).toEqual(
      [0],
    );
    const light = emittersOf("SharedFX/ItemGold.pkfx");
    expect(light[0]?.FilterMode).toBe(1);
    expect(light[0]?.effect?.beneath).toBe(true);
  });

  it("has Reforged's own where that shows an effect otherwise, or alone has it", () => {
    const glow = model({ Path: "SharedFX/Hero_Glow.pkfx" });
    const [own, reforged] = (["de", "hd"] as const).map(
      (mode) => withEffects(glow, ...stand, mode).ParticleEmitters2?.[1]?.Alpha?.[1] ?? 0,
    );
    expect(reforged).toBeGreaterThan(0);
    expect(reforged).toBeLessThan(own ?? 0);
    const gate = model({ Path: "Buildings/WayGate.pkfx" });
    expect(withEffects(gate, ...stand, "hd").ParticleEmitterPopcorns).toEqual([]);
    expect(withEffects(gate, ...stand, "de").ParticleEmitterPopcorns).toHaveLength(1);
  });

  it("has a wall's rays start along a line, and turn as the wall does", () => {
    const wall = withEffects(model({ Path: "Doodads/ForceWall.pkfx" }), ...stand);
    const rays = wall.ParticleEmitters2?.[1];
    expect(rays?.Width).toBe(0);
    expect(rays?.Length).toBeGreaterThan(500);
    expect(rays?.effect?.upright).toBe(false);
    // So does the end that they hang from, over the wall's place.
    expect(rays?.PivotPoint?.[2]).toBeGreaterThan(60);
    expect(rays?.effect?.rise).toBe(0);
  });

  it("has a ray stand over its effect however that turns, from an end as high over it as the ray is tall", () => {
    const runes = withEffects(model({ Path: "SharedFX\\MagicRunes.pkfx" }), ...stand);
    const rays = (runes.ParticleEmitters2 ?? []).filter(({ TailLength }) => TailLength);
    expect(rays.length).toBeGreaterThan(0);
    for (const { PivotPoint, TailLength = 0, effect } of rays) {
      expect(PivotPoint).toEqual([1, 2, 60]);
      expect(effect?.upright).toBe(true);
      expect(effect?.rise).toBeGreaterThanOrEqual(TailLength);
    }
  });

  it("leaves out an effect whose rate is 0 all through the sequence", () => {
    const rate = (...rates: [number, number][]) => ({
      Keys: rates.map(([Frame, value]) => ({ Frame, Vector: [value] })),
    });
    const shown = (EmissionRate: unknown, [name, moment] = stand) =>
      withEffects(model({ Path: brazier, EmissionRate }), name, moment).ParticleEmitters2?.length ??
      0;
    expect(shown(rate([1000, 0], [3000, 0], [3033, 1]))).toBe(1);
    expect(shown(rate([1000, 0], [2000, 1], [3000, 0]))).toBeGreaterThan(1);
    expect(shown(rate([1000, 1], [3000, 1], [3033, 0]))).toBeGreaterThan(1);
    // Where it is held, only what it gives there counts.
    const ended: Start = ["Death", { ...death[1], at: 5000, held: true }];
    expect(shown(rate([3033, 1], [4000, 1], [4100, 0], [5000, 0]), ended)).toBe(1);
    expect(shown(rate([3033, 0], [5000, 1]), ended)).toBeGreaterThan(1);
    // By a global sequence it has keys of that alone.
    const global = (...rates: [number, number][]) => ({ ...rate(...rates), GlobalSeqId: 0 });
    expect(shown(global([0, 0], [900, 0], [1000, 1]))).toBe(1);
    expect(shown(global([0, 0], [900, 1]))).toBeGreaterThan(1);
  });

  it("knows of some effects that they show nothing", () => {
    const { ParticleEmitters2, ParticleEmitterPopcorns } = withEffects(
      model({ Path: "Doodads/LightningBolt.pkfx" }),
      ...stand,
    );
    expect(ParticleEmitters2).toHaveLength(1);
    expect(ParticleEmitterPopcorns).toEqual([]);
  });

  it("leaves out what does not show in the sequence, and keeps what is not known", () => {
    const lamp = { Path: "SharedFX/Lamp.pkfx" };
    const { ParticleEmitters2, ParticleEmitterPopcorns } = withEffects(
      model(
        { Path: brazier, AnimVisibilityGuide: "Always=on, Death=off" },
        { ...lamp, AnimVisibilityGuide: "Death=off" },
        { ...lamp, AnimVisibilityGuide: "Always=on" },
      ),
      ...death,
    );
    expect(ParticleEmitters2).toHaveLength(1);
    expect(ParticleEmitterPopcorns).toHaveLength(1);
  });

  it("gives a model without effects back as it is", () => {
    const { ParticleEmitterPopcorns: _, ...plain } = model();
    expect(withEffects(plain, ...stand)).toEqual(plain);
  });
});
