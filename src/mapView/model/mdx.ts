/**
 * Reads the game's MDX files, and MDL text, with war3-model (wc3-dev's fork, which knows the game's version 1800 files), and
 * what the view needs of them beside the geometry: which bones move each vertex, and which animation a thing stands in.
 */
import { parseMDL, parseMDX } from "war3-model";
import type { ParsedEffect } from "./effects.ts";
import type { ParsedEmitter } from "./emitters.ts";
import type { ParsedLayer, ParsedTexture } from "./layers.ts";
import { hasColor } from "./looks.ts";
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
 * Whether the view has no use for a chunk that war3-model cannot read in some files: cameras (LSwm's windmill, IOt0's throne), and
 * the pose of the bones, the file for the face and Reforged's effects in a file from before version 900. Nor for ribbons, but other
 * nodes hang on those of some models (the spirit of vengeance), so only those go whose colour has keys.
 */
function isUnused(tag: string, chunk: Uint8Array, version: number): boolean {
  if (tag === "CORN") return version < 900;
  if (tag === "RIBB") return new TextDecoder("latin1").decode(chunk).includes("KRCO");
  return ["CAMS", "BPOS", "FAFX"].includes(tag);
}

/**
 * An MDX file without the chunks that the view has no use for. No chunk is said to be longer than what is left of the file:
 * war3-model goes back in it by a size with its highest bit set, and may do so for ever.
 */
function trimmed(bytes: Uint8Array): ArrayBuffer {
  const out = new Uint8Array(bytes.length);
  const [from, to] = [bytes, out].map(
    (each) => new DataView(each.buffer, each.byteOffset, each.byteLength),
  ) as [DataView, DataView];
  out.set(bytes.subarray(0, 4));
  let length = 4;
  let version = 800;
  for (let at = 4; at + 8 <= bytes.length; ) {
    const size = Math.min(from.getUint32(at + 4, true), bytes.length - at - 8);
    const tag = String.fromCharCode(...bytes.subarray(at, at + 4));
    if (tag === "VERS" && size >= 4) version = from.getUint32(at + 8, true);
    if (!isUnused(tag, bytes.subarray(at + 8, at + 8 + size), version)) {
      out.set(bytes.subarray(at, at + 8 + size), length);
      to.setUint32(length + 4, size, true);
      length += 8 + size;
    }
    at += 8 + size;
  }
  return out.buffer.slice(0, length);
}

/**
 * MDL text as war3-model can read it: without comments, which World Editor writes behind the matrices of a BindPose too, and what
 * is empty before its first word. What a node does not take from its parent is there one by one, and an emitter of other models
 * has a node before it, as war3-model keeps none for it and then finds none of its number.
 */
function plainText(written: string): string {
  return written
    .replace(/"[^"]*"|\/\/[^\n]*/g, (part) => (part.startsWith("/") ? "" : part))
    .trimStart()
    .replace(/\bDontInherit\s*\{([^{},]*,[^{}]*)\}/g, (_, words: string) =>
      (words.match(/\w+/g) ?? []).map((word) => `DontInherit { ${word} }`).join(", "),
    )
    .replace(
      /\bParticleEmitter\s*(?:"[^"]*"\s*)?\{[^{}]*?\bObjectId\s+(\d+)/g,
      (emitter, id: string) => `Helper "" { ObjectId ${id}, }\n${emitter}`,
    );
}

/** MDL text's model with the colours of its geosets as an MDX file has them: a flag says that there is one, and its keys have blue first. */
function colored(model: ReturnType<typeof parseMDL>): typeof model {
  for (const anim of model.GeosetAnims) {
    if (!anim.Color) continue;
    anim.Flags |= hasColor;
    if (!isTrack(anim.Color)) continue;
    for (const { Vector, InTan, OutTan } of anim.Color.Keys) {
      for (const color of [Vector, InTan, OutTan]) color?.reverse();
    }
  }
  return model;
}

/** A model from its file, MDX or MDL, in what the view reads of it; throws for one that cannot be read. */
export function readModel(bytes: Uint8Array): ParsedModel {
  if (new TextDecoder().decode(bytes.subarray(0, 4)) === "MDLX")
    return parseMDX(trimmed(bytes)) as unknown as ParsedModel;
  const text = plainText(new TextDecoder().decode(bytes));
  if (!/^Version\b/.test(text)) throw new Error("It is neither MDX nor MDL.");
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
