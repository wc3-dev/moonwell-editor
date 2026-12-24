/**
 * The models the map view draws: each cut down to what the view draws of it, the geosets of the most detailed level that
 * its pose shows, with their materials' layers (layers.ts) and the pose's animation, sampled for the graphics card to play
 * (animation.ts). A model whose bones keep still is stored as it stands, so the card need not move it each frame: a map's
 * thousands of trees mostly stand still.
 */
import { mat4, vec3 } from "gl-matrix";
import type { GraphicsMode } from "../../bridge/index.ts";
import {
  type Animation,
  framesOf,
  type Loop,
  loopLength,
  momentIn,
  mostAlpha,
  type Sampled,
  sampleAnimation,
} from "./animation.ts";
import { withEffects } from "./effects.ts";
import {
  emittersOf,
  emitterTexels,
  givesIn,
  keyedOf,
  type MapEmitter,
  type ParsedEmitter,
} from "./emitters.ts";
import { blends, type LayerTexture, layersOf, type ModelLayer, textureAt } from "./layers.ts";
import {
  BoneSets,
  isStand,
  type ParsedGeoset,
  type ParsedModel,
  type ParsedSequence,
  readModel,
  sequenceFor,
  skinOf,
} from "./mdx.ts";
import { facing, motionOf, posesAt, withParents } from "./nodes.ts";
import { changes, globalOf, isTrack, type Moment, numberAt, valueAt, vectorAt } from "./tracks.ts";

/** A layer of a geoset, with the place of its look (see `lookOfLayer`) among the model's. */
export type MapLayer = ModelLayer & {
  look: number;
  /** The textures it shows one after the other, by their numbers in the model; none for a layer of one. */
  pages: ReadonlyMap<number, LayerTexture> | null;
};

/** One geoset as the view draws it. */
export type MapGeoset = {
  positions: Float32Array;
  normals: Float32Array;
  /** An HD geoset's tangents, four numbers a vertex (the fourth the bitangent's side); null without. */
  tangents: Float32Array | null;
  /** Its one or two sets of texture coordinates. */
  coordinates: Float32Array[];
  indices: Uint16Array;
  /** Each vertex's four sets of bones and their weights out of 255, by the animation's. */
  bones: Uint16Array;
  weights: Uint8Array;
  /** Its place among what blends of the model (see gl/turns.ts): the higher over the lower. */
  priority: number;
  /** The middle of the extents its file gives it, in no pose. */
  middle: [number, number, number];
  /** The place of its look, its colour and alpha, among the model's. */
  look: number;
  /** Whether it hides what is behind it: its first layer does, and it is never see-through. */
  solid: boolean;
  /** Its layers, the first drawn first. */
  layers: MapLayer[];
};

/** Another model that a model brings along (a dead gate its broken doors), and where it stands in it. */
export type ModelLink = { path: string; matrix: mat4 };

/** A model as the view draws it in one pose; no geosets and no emitters for one that draws nothing itself. */
export type MapModel = {
  geosets: MapGeoset[];
  /** The models it brings along in that pose. */
  links: ModelLink[];
  /** What gives off particles in that pose. */
  emitters: MapEmitter[];
  /** Whether it shows effects too that are not known (see effects.ts), and so not drawn. */
  effects: boolean;
  animation: Animation;
  loop: Loop;
};

/**
 * What a thing does while a view shows it: lie dead, keep still as its Stand starts, or stand, in the animation with most of
 * these words; or go through one of its model's animations, by its number, over and over.
 */
export type Pose = "death" | "still" | readonly string[] | number;

/** Texels a layer's look takes. */
export const layerTexels = 3;

/** Below this a geoset or a layer is not seen, and above the other it is not see-through. */
const seen = 0.01;
const full = 0.99;

/** The bit of a geoset animation's flags that says it has a colour. */
const hasColor = 2;

function middleOf({ MinimumExtent, MaximumExtent }: ParsedGeoset): [number, number, number] {
  const middle = (axis: number) =>
    ((MinimumExtent?.[axis] ?? 0) + (MaximumExtent?.[axis] ?? 0)) / 2;
  return [middle(0), middle(1), middle(2)];
}

// What gives a geoset its colour and alpha at a moment: red, green, blue and alpha.
function lookOfGeoset(model: ParsedModel, index: number) {
  const own = model.GeosetAnims.filter((each) => each.GeosetId === index);
  return {
    values: own.flatMap(({ Alpha, Color, Flags }) => (Flags & hasColor ? [Alpha, Color] : [Alpha])),
    at(moment: Moment): [number, number, number, number] {
      const look: [number, number, number, number] = [1, 1, 1, 1];
      for (const { Alpha, Color, Flags } of own) {
        look[3] *= numberAt(Alpha, moment, 1);
        if ((Flags & hasColor) === 0) continue;
        const color = vectorAt(Color, moment, [1, 1, 1]);
        // A plain one has its red first, the keys of one that changes their blue (both seen in 3.0.1).
        if (isTrack(Color)) color.reverse();
        for (let part = 0; part < 3; part++) look[part] = (look[part] ?? 1) * (color[part] ?? 1);
      }
      return look;
    },
  };
}

// What gives a layer its look at a moment: its alpha, how much light its emissive map gives and how strong its edges'
// colour is; then two rows that move its texture's coordinates, moved, then turned and scaled about the texture's middle.
function lookOfLayer(model: ParsedModel, { source }: ModelLayer) {
  const movement = model.TextureAnims?.[source.TVertexAnimId ?? -1];
  const { Translation, Rotation, Scaling } = movement ?? {};
  const { Alpha, EmissiveGain, FresnelOpacity } = source;
  return {
    values: [Alpha, EmissiveGain, FresnelOpacity, Translation, Rotation, Scaling],
    at(moment: Moment): number[] {
      const look = [
        numberAt(Alpha, moment, 1),
        numberAt(EmissiveGain, moment, 1),
        numberAt(FresnelOpacity, moment, 0),
        0,
      ];
      const [x = 0, y = 0] = valueAt(Translation, moment) ?? [];
      const [, , z = 0, w = 1] = valueAt(Rotation, moment) ?? [];
      const [across = 1, down = 1] = valueAt(Scaling, moment) ?? [];
      const [cos, sin] = [w * w - z * z, 2 * w * z];
      const row = (a: number, b: number) => [a, b, 0.5 + a * (x - 0.5) + b * (y - 0.5), 0];
      return [...look, ...row(across * cos, -across * sin), ...row(down * sin, down * cos)];
    },
  };
}

// The textures a layer shows one after the other; null for a layer of one.
function pagesOf(model: ParsedModel, { source }: ModelLayer): MapLayer["pages"] {
  const keys = (source.TextureID as { Keys?: { Vector: ArrayLike<number> }[] } | undefined)?.Keys;
  if (!keys) return null;
  const pages = new Map<number, LayerTexture>();
  for (const { Vector } of keys) {
    const page = textureAt(model.Textures, Vector[0]);
    if (page) pages.set(Vector[0] ?? 0, page);
  }
  return pages.size > 1 ? pages : null;
}

/** The texture a layer shows, `time` milliseconds after its model's loop began. */
export function pageAt(layer: MapLayer, loop: Loop, time: number): LayerTexture {
  const number = numberAt(layer.source.TextureID, momentIn(loop, time), -1);
  return layer.pages?.get(number) ?? layer.texture;
}

// Whether all of a model's geosets show nothing at a moment.
function isUnseen(model: ParsedModel, moment: Moment): boolean {
  return model.Geosets.every((geoset, index) => {
    if ((geoset.LevelOfDetail ?? 0) !== 0) return true;
    const alpha = lookOfGeoset(model, index).at(moment)[3];
    const { Layers = [] } = model.Materials[geoset.MaterialID] ?? {};
    return Layers.every((layer) => alpha * numberAt(layer.Alpha, moment, 1) < seen);
  });
}

/** The sequence a pose plays, if its model has any, and whether it is the one a thing dies in, or one asked for by its number. */
type Played = { sequence: ParsedSequence | undefined; dead: boolean; chosen: boolean };

function playedIn(model: ParsedModel, pose: Pose): Played {
  if (typeof pose === "number")
    return { sequence: model.Sequences[pose], dead: false, chosen: true };
  const names = model.Sequences.map((sequence) => sequence.Name);
  const death = pose === "death" ? sequenceFor(names, "death") : -1;
  const words = typeof pose === "string" ? [] : pose;
  const sequence = model.Sequences[death >= 0 ? death : sequenceFor(names, "stand", words)];
  return { sequence, dead: death >= 0, chosen: false };
}

// The stretch of its time a pose shows. The game has a model's Stand over and over even where it is one that builds the model
// up from nothing, so some of its bridges come and go (seen in 3.0.1); the view keeps those as they end.
function loopOf(model: ParsedModel, pose: Pose, { sequence, dead, chosen }: Played): Loop {
  const [from = 0, to = 0] = Array.from(sequence?.Interval ?? []);
  const globals = Array.from(model.GlobalSequences ?? []);
  const loop = { from, to, hold: null, globals, length: 0 };
  if (chosen) return loop;
  if (pose === "still") return { ...loop, hold: from };
  const ended = { ...loop, hold: to };
  const unseenAt = (loop: Loop) => isUnseen(model, momentIn(loop, 0));
  const builds = sequence?.NonLooping === true && unseenAt(loop) && !unseenAt(ended);
  return dead || builds ? ended : loop;
}

/**
 * How often the game plays a stand that has a rarity instead of the one without (measured in 3.0.1 on the shoreline's splash, whose
 * rarity is 3: 81 of them in 15 pictures of 131 pieces of shore).
 */
const rarely = 0.09;

// What a model of emitters alone gives off besides `usual` in its rarer stands, which the game plays now and then between the
// others, as the shoreline's splash (seen in 3.0.1): a round of each is all of its stand.
function rareEmitters(
  model: ParsedModel,
  { sequence, dead, chosen }: Played,
  usual: readonly ParsedEmitter[],
  place: Parameters<typeof emittersOf>[3],
): MapEmitter[] {
  if (model.Geosets.length > 0 || !sequence || dead || chosen) return [];
  const lengthOf = ({ Interval }: ParsedSequence) => (Interval[1] ?? 0) - (Interval[0] ?? 0);
  const rare = model.Sequences.filter(({ Name, Rarity = 0 }) => Rarity > 0 && isStand(Name));
  return rare.flatMap((other) => {
    const [from = 0, to = 0] = Array.from(other.Interval);
    const globals = Array.from(model.GlobalSequences ?? []);
    const loop = { from, to, hold: null, globals, length: lengthOf(other) };
    const start = momentIn(loop, 0);
    const own = (model.ParticleEmitters2 ?? []).filter(
      (emitter) => !usual.includes(emitter) && givesIn(emitter, start),
    );
    const every = (lengthOf(sequence) * (1 - rarely) + lengthOf(other) * rarely) / 1000;
    return emittersOf(
      { ...model, ParticleEmitters2: own },
      loop,
      lengthOf(other) / 1000,
      place,
    ).map((emitter) => ({
      ...emitter,
      apart: true,
      chance: Math.min((rarely * emitter.round) / every, 1),
    }));
  });
}

// The models that a model's attachments bring along as a loop starts.
function linksOf(model: ParsedModel, loop: Loop): ModelLink[] {
  const start = momentIn(loop, 0);
  const pose = posesAt(model.Nodes, start);
  return (model.Attachments ?? []).flatMap(({ ObjectId, Path, Visibility }) => {
    if (!Path || numberAt(Visibility, start, 1) < seen) return [];
    const [x = 0, y = 0, z = 0] = Array.from(model.Nodes[ObjectId]?.PivotPoint ?? []);
    const matrix = mat4.translate(mat4.create(), pose(ObjectId).matrix, [x, y, z]);
    return [{ path: Path, matrix }];
  });
}

/** What the view draws of a parsed model in a pose, leaving out what the pose never shows. */
export function mapModel(file: ParsedModel, pose: Pose = [], mode: GraphicsMode = "de"): MapModel {
  const played = playedIn(file, pose);
  const model = withEffects(file, played.sequence, mode);
  const sets = new BoneSets();
  const loop = loopOf(model, pose, played);
  const start = momentIn(loop, 0);

  type Look = { values?: unknown[]; at(moment: Moment): readonly number[] };
  const looks: { at: number; look: Look }[] = [];
  let texels = 0;
  const place = (look: Look, size: number): number => {
    const at = texels;
    looks.push({ at, look });
    texels += size;
    return at;
  };
  const found = model.Geosets.flatMap((geoset, index) => {
    const material = model.Materials[geoset.MaterialID];
    if ((geoset.LevelOfDetail ?? 0) !== 0 || !material) return [];
    const layers = layersOf(material.Layers, model.Textures);
    if (layers.length === 0) return [];
    const look = place(lookOfGeoset(model, index), 1);
    const count = geoset.Vertices.length / 3;
    const sized = geoset.TVertices.filter((set) => set.length === count * 2);
    const tangents = layers.some((layer) => layer.hd) && geoset.Tangents?.length === count * 4;
    const drawn: MapGeoset = {
      positions: Float32Array.from(geoset.Vertices),
      normals: Float32Array.from(geoset.Normals),
      tangents: tangents ? Float32Array.from(geoset.Tangents ?? []) : null,
      coordinates:
        sized.length > 0
          ? sized.slice(0, 2).map((set) => Float32Array.from(set))
          : [new Float32Array(count * 2)],
      indices: Uint16Array.from(geoset.Faces),
      ...skinOf(geoset, sets),
      priority: material.PriorityPlane ?? 0,
      middle: middleOf(geoset),
      look,
      solid: false,
      layers: layers.map((layer) => ({
        ...layer,
        look: place(lookOfLayer(model, layer), layerTexels),
        pages: pagesOf(model, layer),
      })),
    };
    return [drawn];
  });

  const giving = (model.ParticleEmitters2 ?? []).filter((emitter) => givesIn(emitter, start));
  const stand = giving.map(({ ObjectId }) => ObjectId);
  const nodes = withParents(model.Nodes, [...sets.list.flat(), ...stand]);
  const motion = motionOf(model.Nodes, nodes, start);
  const flips = found.flatMap(({ layers }) => layers.map((layer) => layer.source.TextureID));
  const keyed = [...looks.flatMap(({ look }) => look.values), ...giving.flatMap(keyedOf)];
  const moving = [...keyed, ...flips].filter((value) => changes(value, start));
  for (const value of moving) {
    const global = globalOf(value);
    if (global !== null) motion.globals.add(global);
  }
  const plays = motion.own || moving.some((value) => globalOf(value) === null);
  const rounds = [...motion.globals].map((global) => loop.globals[global] ?? 0);
  loop.length = loopLength(loop.hold === null ? loop.to - loop.from : 0, plays, rounds);

  const { frames, rate } = framesOf(loop);
  const putLook = (look: Look) => place(look, emitterTexels);
  const emitters = [
    ...emittersOf({ ...model, ParticleEmitters2: giving }, loop, frames / rate, putLook),
    ...rareEmitters(model, played, giving, putLook),
  ];

  const sampled: Sampled = {
    loop,
    nodes: model.Nodes,
    bones: sets.list,
    looks: texels,
    look(moment, into) {
      for (const { at, look } of looks) into.set(look.at(moment), at * 4);
    },
  };
  const animation = sampleAnimation(sampled);

  const geosets = found.flatMap((geoset) => {
    const alpha = mostAlpha(animation, geoset.look);
    const shown = geoset.layers.filter(({ look }) => alpha * mostOf(animation, look) >= seen);
    const [first] = shown;
    if (!first) return [];
    const covers = first.blend === blends.none || first.blend === blends.key;
    const solid = covers && alpha * mostOf(animation, first.look) >= full;
    return [{ ...geoset, layers: shown, solid }];
  });
  const links = linksOf(model, loop);
  const effects = (model.ParticleEmitterPopcorns ?? []).length > 0;
  return settled({ geosets, links, emitters, effects, animation, loop });
}

/** The most a layer's alpha, its look's first number, is over an animation's frames. */
function mostOf({ values, looks }: Animation, look: number): number {
  let most = 0;
  for (let at = look * 4; at < values.length; at += looks * 4)
    most = Math.max(most, values[at] ?? 0);
  return most;
}

// A model whose bones keep still and do not face the camera, moved into its one pose; any other as it is.
function settled(model: MapModel): MapModel {
  const { animation } = model;
  const { poses, bones, boneTexels } = animation;
  if (bones === 0 || animation.poseFrames > 1) return model;
  for (let at = 15; at < poses.length && boneTexels > 3; at += boneTexels * 4) {
    if (poses[at] !== facing.none) return model;
  }
  const matrix = (bone: number): mat4 => {
    const from = bone * boneTexels * 4;
    const rows = Array.from({ length: 12 }, (_, i) => poses[from + i] ?? 0);
    const made = mat4.create();
    rows.forEach((value, i) => {
      made[(i % 4) * 4 + Math.floor(i / 4)] = value;
    });
    return made;
  };
  const matrices = Array.from({ length: bones }, (_, bone) => matrix(bone));
  const geosets = model.geosets.map((geoset) => {
    const { positions, normals, tangents } = geoset;
    for (let v = 0; v < positions.length / 3; v++) {
      const whole = blendOf(geoset, v, matrices);
      if (!whole) continue;
      move(positions, v * 3, whole, true);
      move(normals, v * 3, whole, false);
      if (tangents) move(tangents, v * 4, whole, false);
    }
    return geoset;
  });
  const still = { ...animation, bones: 0, poses: new Float32Array(), poseFrames: 1 };
  return { ...model, geosets, animation: still };
}

// The weighted mean of a vertex's matrices; null for a vertex without weights, which stays put.
function blendOf({ bones, weights }: MapGeoset, vertex: number, matrices: mat4[]): mat4 | null {
  const sum = new Float32Array(16) as mat4;
  let total = 0;
  for (let j = vertex * 4; j < vertex * 4 + 4; j++) {
    const weight = weights[j] ?? 0;
    const matrix = matrices[bones[j] ?? 0];
    if (weight === 0 || !matrix) continue;
    mat4.multiplyScalarAndAdd(sum, sum, matrix, weight);
    total += weight;
  }
  return total > 0 ? mat4.multiplyScalar(sum, sum, 1 / total) : null;
}

function move(list: Float32Array, at: number, matrix: mat4, point: boolean): void {
  const v = vec3.fromValues(list[at] ?? 0, list[at + 1] ?? 0, list[at + 2] ?? 0);
  if (point) vec3.transformMat4(v, v, matrix);
  else {
    const [x = 0, y = 0, z = 0] = v;
    for (let row = 0; row < 3; row++) {
      v[row] = (matrix[row] ?? 0) * x + (matrix[4 + row] ?? 0) * y + (matrix[8 + row] ?? 0) * z;
    }
  }
  list.set(v, at);
}

/** The model at a game file's URL as the view draws it in a pose; null when it is missing or cannot be read. */
export async function loadModel(
  url: string,
  pose: Pose = [],
  mode: GraphicsMode = "de",
): Promise<MapModel | null> {
  try {
    const response = await fetch(url);
    if (!response.ok) return null;
    return mapModel(readModel(await response.arrayBuffer()), pose, mode);
  } catch {
    return null;
  }
}
