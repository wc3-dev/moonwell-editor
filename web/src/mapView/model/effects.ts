/**
 * The effects of Reforged and Definitive Edition: their models name files of another program (PopcornFX), whose format is
 * closed. Those most used are described anew (effectParts.ts) and become particle emitters like those the game's own models
 * have (emitters.ts); a model keeps the others, which cannot be drawn.
 */
import type { GraphicsMode } from "../../bridge/index.ts";
import { type Color, type Part, partsOf } from "./effectParts.ts";
import { given, type ParsedEmitter } from "./emitters.ts";
import type { ParsedTexture } from "./layers.ts";
import type { ParsedModel, ParsedSequence } from "./mdx.ts";
import type { ModelNode } from "./nodes.ts";
import { changes, numberAt } from "./tracks.ts";

/** An effect as a model's file has it: a node with the effect's file, in which sequences it shows, and how much it gives. */
export type ParsedEffect = ModelNode & {
  Path?: string;
  AnimVisibilityGuide?: string;
  EmissionRate?: unknown;
};

/**
 * Whether an effect shows while a sequence plays. Its file says so by names, "Always=on, Death=off": what counts is the name
 * with most of the sequence's words of those that have no others, and Always where none has; without either it shows.
 */
export function showsIn(guide: string | undefined, sequence: string): boolean {
  const wordsOf = (name: string) =>
    name
      .toLowerCase()
      .split(/[^a-z0-9]+/)
      .filter((word) => word !== "");
  const words = wordsOf(sequence);
  let shows = true;
  let most = -1;
  for (const entry of (guide ?? "").split(",")) {
    const [name = "", value] = entry.split("=");
    const own = wordsOf(name);
    const always = own.length === 1 && own[0] === "always";
    const count = always ? 0 : own.length;
    if (value === undefined || count <= most) continue;
    if (!always && !own.every((word) => words.includes(word))) continue;
    shows = value.trim().toLowerCase() !== "off";
    most = count;
  }
  return shows;
}

/**
 * Whether an effect gives off anything while a sequence plays: a rate its file has at 0 all through it lets nothing show, though
 * its visibility counts for nothing (seen in 3.0.1 on the human towers and the plague cauldron).
 */
function givesAny(
  { EmissionRate }: ParsedEffect,
  interval: ArrayLike<number> | undefined,
): boolean {
  const [from = 0, to = 0] = Array.from(interval ?? []);
  const moment = { from, to, at: from, held: false, globals: [], time: 0 };
  return numberAt(EmissionRate, moment, 1) > 0 || changes(EmissionRate, moment);
}

/** The bits of an emitter's flags: unshaded, going where it goes, and lying flat. */
const flags = { unshaded: 0x8000, follows: 0x80000, flat: 0x100000 };

/** An emitter's own numbers for blending over what is there, and for adding to it. */
const filters = { blend: 0, add: 1 };

const isColor = (color: Part["color"]): color is Color => typeof color[0] === "number";

// A part of an effect as an emitter where the effect is.
function emitterOf(effect: ParsedEffect, part: Part, texture: number): ParsedEmitter {
  const { grid = [1, 1], color, life, size, tall, up = 0, around = 0 } = part;
  const [width, length] = typeof around === "number" ? [around, around] : around;
  const [x = 0, y = 0, z = 0] = Array.from(effect.PivotPoint ?? []);
  // What its alpha cannot hold goes to its colours, which count in linear light.
  const over = Math.max(part.alpha, 1) ** (1 / 2.4);
  const colors = isColor(color) ? [color, color, color] : color;
  const pages = part.still ? 1 : grid[0] * grid[1];
  const half = Math.floor(pages / 2);
  return {
    ObjectId: effect.ObjectId,
    Flags: flags.unshaded | (part.follows ? flags.follows : 0) | (part.flat ? flags.flat : 0),
    // A ray hangs from its upper end.
    PivotPoint: [x, y, z + up + (tall ?? 0)],
    TextureID: texture,
    effect: {
      team: part.team ?? false,
      upright: !part.along,
      over: part.over ?? 0,
      beneath: part.beneath ?? false,
    },
    FilterMode: part.covers ? filters.blend : filters.add,
    Columns: grid[0],
    Rows: grid[1],
    LifeSpanUVAnim: [0, Math.max(half - 1, 0), 1],
    DecayUVAnim: [half, pages - 1, 1],
    FrameFlags: tall ? 2 : 1,
    TailLength: tall ?? 0,
    LifeSpan: life,
    EmissionRate: part.count / life / given,
    // One that stays where it is goes just enough to have a way to lie or stand along.
    Speed: part.speed ?? 1,
    Variation: part.speed ? 0.3 : 0,
    Latitude: part.flat ? 90 : (part.spread ?? 0),
    Width: width,
    Length: length,
    SegmentColor: colors.map((each) => each.map((value) => value * over)),
    Alpha: [0, Math.min(part.alpha, 1) * 255, 0],
    ParticleScaling: typeof size === "number" ? [size, size, size] : size,
  };
}

/**
 * A model with the effects a sequence shows of it: those known as particle emitters of its own, with their pictures among its
 * textures, and as effects only those that are not known.
 */
export function withEffects(
  model: ParsedModel,
  sequence: Pick<ParsedSequence, "Name" | "Interval"> | undefined,
  mode: GraphicsMode = "de",
): ParsedModel {
  const { ParticleEmitterPopcorns } = model;
  if (!ParticleEmitterPopcorns) return model;
  const textures: ParsedTexture[] = [...model.Textures];
  const pictures = new Map<string, number>();
  const place = (picture: string): number => {
    const at = pictures.get(picture) ?? textures.push({ Image: `Textures/FX/${picture}.dds` }) - 1;
    pictures.set(picture, at);
    return at;
  };
  const emitters: ParsedEmitter[] = [];
  const unknown = ParticleEmitterPopcorns.filter((effect) => {
    if (!showsIn(effect.AnimVisibilityGuide, sequence?.Name ?? "")) return false;
    if (!givesAny(effect, sequence?.Interval)) return false;
    const name = /([^\\/]*?)(\.[a-z]+)?$/i.exec(effect.Path ?? "")?.[1] ?? "";
    const parts = partsOf(name.toLowerCase(), mode);
    for (const part of parts ?? []) emitters.push(emitterOf(effect, part, place(part.picture)));
    return !parts;
  });
  return {
    ...model,
    Textures: textures,
    ParticleEmitters2: [...(model.ParticleEmitters2 ?? []), ...emitters],
    ParticleEmitterPopcorns: unknown,
  };
}
