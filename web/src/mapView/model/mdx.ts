/**
 * Reads the game's MDX files, and MDL text, with war3-model (wc3-dev's fork, which knows the game's version 1800 files), and
 * what the view needs of them beside the geometry: which bones move each vertex, and which animation a thing stands in.
 */
import { parseMDL, parseMDX } from "war3-model";
import type { ParsedEffect } from "./effects.ts";
import type { ParsedEmitter } from "./emitters.ts";
import type { ParsedLayer, ParsedTexture } from "./layers.ts";
import type { Nodes } from "./nodes.ts";
import { isTrack, type Track } from "./tracks.ts";

/** A geoset as war3-model parses it, in what the view reads of it. */
export type ParsedGeoset = {
  Name?: string;
  Vertices: ArrayLike<number>;
  Normals: ArrayLike<number>;
  Tangents?: Float32Array;
  TVertices: readonly ArrayLike<number>[];
  Faces: ArrayLike<number>;
  VertexGroup: ArrayLike<number>;
  Groups: readonly (readonly number[])[];
  /** Each vertex's four bones, by the geoset's list of them, and their weights out of 255; an HD geoset's alone. */
  SkinWeights?: Uint8Array;
  MaterialID: number;
  LevelOfDetail?: number;
} & Extents;

/** Whether an animation is one a thing stands in, by its name. */
export const isStand = (name: string): boolean => wordsOf(name).includes("stand");

/** The box around something, as a file gives it. */
export type Extents = { MinimumExtent?: ArrayLike<number>; MaximumExtent?: ArrayLike<number> };

/** An animation of a model: from which to which of its frames it goes; the greater its rarity, the seldomer it is played. */
export type ParsedSequence = Extents & {
  Name: string;
  Interval: ArrayLike<number>;
  NonLooping?: boolean;
  Rarity?: number;
};

/** A model as war3-model parses it, in what the view reads of it. */
export type ParsedModel = {
  Info?: Extents;
  Sequences: readonly ParsedSequence[];
  GlobalSequences?: ArrayLike<number>;
  Textures: readonly ParsedTexture[];
  Materials: readonly {
    PriorityPlane?: number;
    Shader?: string;
    Layers: readonly ParsedLayer[];
  }[];
  TextureAnims?: readonly { Translation?: Track; Rotation?: Track; Scaling?: Track }[];
  Geosets: readonly ParsedGeoset[];
  GeosetAnims: readonly {
    GeosetId: number | null;
    Alpha: unknown;
    Color: unknown;
    Flags: number;
  }[];
  Nodes: Nodes;
  /** Where other things hang on it; one with a path brings that model along while it shows. */
  Attachments?: readonly { ObjectId: number; Path?: string; Visibility?: unknown }[];
  ParticleEmitters2?: readonly ParsedEmitter[];
  /** Reforged's effects, files of PopcornFX. */
  ParticleEmitterPopcorns?: readonly ParsedEffect[];
  Cameras?: readonly unknown[];
};

/**
 * An MDX file without its cameras, which the view has no use for: war3-model refuses a whole file for a track of one that it does
 * not know (LSwm's windmill and IOt0's throne had such).
 */
function withoutCameras(bytes: Uint8Array): ArrayBuffer {
  const sizes = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const kept: Uint8Array[] = [];
  let from = 0;
  for (let at = 4; at + 8 <= bytes.length; ) {
    const end = Math.min(at + 8 + sizes.getUint32(at + 4, true), bytes.length);
    if (String.fromCharCode(...bytes.subarray(at, at + 4)) === "CAMS") {
      kept.push(bytes.subarray(from, at));
      from = end;
    }
    at = end;
  }
  kept.push(bytes.subarray(from));
  const out = new Uint8Array(kept.reduce((sum, { length }) => sum + length, 0));
  let length = 0;
  for (const part of kept) {
    out.set(part, length);
    length += part.length;
  }
  return out.buffer;
}

/** MDL text's model with the colours of its geosets as an MDX file has them: their keys have blue first. */
function colored(model: ReturnType<typeof parseMDL>): typeof model {
  for (const anim of model.GeosetAnims) {
    if (!isTrack(anim.Color)) continue;
    for (const { Vector, InTan, OutTan } of anim.Color.Keys) {
      for (const color of [Vector, InTan, OutTan]) color?.reverse();
    }
  }
  return model;
}

/**
 * A path of an MDX file, of which war3-model makes a character of each byte, zeros and what is left behind them too: it ends at the
 * first zero and is UTF-8, or else what those characters are.
 */
function pathOf(read: string): string {
  const [path = ""] = read.split("\0");
  try {
    const bytes = Uint8Array.from(path, (character) => character.charCodeAt(0));
    return new TextDecoder("utf-8", { fatal: true }).decode(bytes);
  } catch {
    return path;
  }
}

/** An MDX file's model with its paths as they are written. */
function named(model: ParsedModel): ParsedModel {
  const { Textures, Attachments = [], ParticleEmitterPopcorns = [] } = model;
  for (const texture of Textures) if (texture.Image) texture.Image = pathOf(texture.Image);
  for (const each of [...Attachments, ...ParticleEmitterPopcorns])
    if (each.Path) each.Path = pathOf(each.Path);
  return model;
}

/** A model from its file, MDX or MDL, in what the view reads of it; throws for one that cannot be read. */
export function readModel(bytes: Uint8Array): ParsedModel {
  if (new TextDecoder().decode(bytes.subarray(0, 4)) === "MDLX")
    return named(parseMDX(withoutCameras(bytes)) as unknown as ParsedModel);
  const text = new TextDecoder().decode(bytes);
  if (!/\bVersion\b/.test(text)) throw new Error("It is neither MDX nor MDL.");
  return colored(parseMDL(text)) as unknown as ParsedModel;
}

/** The sets of bones that move a model's vertices, each once: a vertex moves by the mean of a set's bones. */
export class BoneSets {
  readonly list: (readonly number[])[] = [];
  private readonly known = new Map<string, number>();

  /** The number of a set of bones. */
  of(bones: readonly number[]): number {
    const key = bones.join(" ");
    const before = this.known.get(key);
    if (before !== undefined) return before;
    this.known.set(key, this.list.length);
    return this.list.push(bones) - 1;
  }
}

/** Four sets of bones a vertex, by their numbers in a `BoneSets`, and their weights out of 255. */
export type Skin = { bones: Uint16Array; weights: Uint8Array };

/** What moves each vertex of a geoset: an HD one's own bones, or a Classic one's group of them. */
export function skinOf(
  geoset: Pick<ParsedGeoset, "Vertices" | "VertexGroup" | "Groups" | "SkinWeights">,
  sets: BoneSets,
): Skin {
  const count = geoset.Vertices.length / 3;
  const bones = new Uint16Array(count * 4);
  const weights = new Uint8Array(count * 4);
  const skin = geoset.SkinWeights?.length === count * 8 ? geoset.SkinWeights : null;
  for (let v = 0; v < count; v++) {
    if (!skin) {
      bones[v * 4] = sets.of(geoset.Groups[geoset.VertexGroup[v] ?? 0] ?? []);
      weights[v * 4] = 255;
      continue;
    }
    // Those that count first: whether a vertex turns to the camera goes by its first set.
    let at = v * 4;
    for (let j = 0; j < 4; j++) {
      const weight = skin[v * 8 + 4 + j] ?? 0;
      if (weight === 0) continue;
      bones[at] = sets.of((geoset.Groups[skin[v * 8 + j] ?? 0] ?? []).slice(0, 1));
      weights[at++] = weight;
    }
  }
  return { bones, weights };
}

/** The words of a sequence's name, without the number that tells it from others of its kind ("Stand - 2"). */
const wordsOf = (name: string): string[] =>
  name
    .toLowerCase()
    .split(/[^a-z]+/)
    .filter((word) => word !== "");

/** The sequence with a name, or else the first whose name has the same words; -1 for none. */
export function sequenceNamed(names: readonly string[], name: string): number {
  const own = names.findIndex((each) => each.toLowerCase() === name.toLowerCase());
  const words = wordsOf(name).join(" ");
  return own >= 0 ? own : names.findIndex((each) => wordsOf(each).join(" ") === words);
}

/**
 * The sequence a thing stands or dies in: of those with `verb` in their names, the one with most of the words `wanted` (an
 * upgraded building's "upgrade", "first"), then one that starts with the verb ("Attack Stand Ready First" only with a word
 * wanted), then the fewest others, the first of several. A model without a Stand stands in its first sequence; -1 for none.
 */
export function sequenceFor(
  names: readonly string[],
  verb: "stand" | "death",
  wanted: readonly string[] = [],
): number {
  let best = -1;
  let most = Number.NEGATIVE_INFINITY;
  names.forEach((name, index) => {
    const words = wordsOf(name);
    if (!words.includes(verb)) return;
    const found = wanted.filter((word) => words.includes(word)).length;
    const score = found * 100 - (words[0] === verb ? 0 : 50) - (words.length - 1 - found);
    if (score > most) {
      most = score;
      best = index;
    }
  });
  return best < 0 && verb === "stand" && names.length > 0 ? 0 : best;
}
