/**
 * The models the map view draws: each cut down to what the view draws of it, the geosets of the most detailed level that
 * its pose shows, with their materials' layers (layers.ts) and the pose's animation, sampled for the graphics card to play
 * (animation.ts). A model whose bones keep still is stored as it stands, so the card need not move it each frame: a map's
 * thousands of trees mostly stand still.
 */
import { mat4 } from "gl-matrix";
import type { GraphicsMode } from "../../bridge/index.ts";
import {
  type Animation,
  framesOf,
  type Loop,
  loopOver,
  momentIn,
  sampleAnimation,
} from "./animation.ts";
import { withEffects } from "./effects.ts";
import {
  emittedReach,
  emittersOf,
  emitterTexels,
  givesIn,
  keyedOf,
  longestFor,
  type MapEmitter,
  type ParsedEmitter,
} from "./emitters.ts";
import { blends, type LayerTexture, layersOf, type ModelLayer, textureAt } from "./layers.ts";
import { type Look, Looks, layerTexels, lookOfGeoset, lookOfLayer } from "./looks.ts";
import {
  BoneSets,
  isStand,
  type ParsedGeoset,
  type ParsedModel,
  type ParsedSequence,
  readModel,
  sequenceFor,
  sequenceNamed,
  skinOf,
} from "./mdx.ts";
import { motionOf, posesAt, withParents } from "./nodes.ts";
import { settled } from "./settled.ts";
import { changes, globalOf, isStepped, type Moment, mostOf, numberAt, stepAt } from "./tracks.ts";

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
 * these words; or go through one of its model's animations, by its number, over and over, or by its name where that is one of
 * another file's, and stand where this one has none of that name.
 */
export type Pose = "death" | "still" | readonly string[] | number | { name: string };

/** Below this a geoset or a layer is not seen, and above the other it is not see-through. */
const seen = 0.01;
const full = 0.99;

function middleOf({ MinimumExtent, MaximumExtent }: ParsedGeoset): [number, number, number] {
  const middle = (axis: number) =>
    ((MinimumExtent?.[axis] ?? 0) + (MaximumExtent?.[axis] ?? 0)) / 2;
  return [middle(0), middle(1), middle(2)];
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
  if (!layer.pages) return layer.texture;
  const number = stepAt(layer.source.TextureID, momentIn(loop, time), -1);
  return layer.pages.get(number) ?? layer.texture;
}

/** Whether a layer shows another texture as its model's loop goes on. */
export const turnsPages = ({ pages, source }: MapLayer, loop: Loop): boolean =>
  pages !== null && changes(source.TextureID, momentIn(loop, 0));

// Whether each of a model's geosets is of the most detailed level that it has. One that is for none, which newer files say by -1,
// counts as of the finest.
function finestOf({ Geosets }: ParsedModel): boolean[] {
  const levels = Geosets.map(({ LevelOfDetail = 0 }) => Math.max(LevelOfDetail, 0));
  const finest = Math.min(...levels);
  return levels.map((level) => level === finest);
}

// A geoset's normals, one for each vertex: some files have fewer. Those they lack point up.
function normalsOf({ Vertices, Normals }: ParsedGeoset): Float32Array {
  const normals = Float32Array.from({ length: Vertices.length }, (_, at) => (at % 3 === 2 ? 1 : 0));
  normals.set(Array.from(Normals).slice(0, Vertices.length));
  return normals;
}

// Whether all of a model's geosets show nothing at a moment.
function isUnseen(model: ParsedModel, moment: Moment): boolean {
  const finest = finestOf(model);
  return model.Geosets.every((geoset, index) => {
    if (!finest[index]) return true;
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
  if (typeof pose === "object" && "name" in pose) {
    const named = model.Sequences[sequenceNamed(names, pose.name)];
    return named ? { sequence: named, dead: false, chosen: true } : playedIn(model, []);
  }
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
): Omit<MapEmitter, "reach">[] {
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
  const loop = loopOf(file, pose, played);
  const start = momentIn(loop, 0);
  const model = withEffects(file, played.sequence?.Name ?? "", start, mode);
  const [sets, looks] = [new BoneSets(), new Looks()];
  const found = geosetsOf(model, start, sets, looks);
  const giving = (model.ParticleEmitters2 ?? []).filter((emitter) => givesIn(emitter, start));
  const flips = found.flatMap(({ layers }) => layers.map((layer) => layer.source.TextureID));
  const keyed = [...looks.values, ...giving.flatMap(keyedOf), ...flips];
  const stand = giving.map(({ ObjectId }) => ObjectId);
  const moved = withParents(model.Nodes, [...sets.list.flat(), ...stand]);
  Object.assign(loop, wholeOf(model, loop, moved, keyed, giving));
  const poses = [...moved].flatMap((id) => {
    const { Translation, Rotation, Scaling } = model.Nodes[id] ?? {};
    return [Translation, Rotation, Scaling];
  });

  const { frames, rate } = framesOf(loop);
  const place = (look: Look) => looks.place(look, emitterTexels);
  const emitters = [
    ...emittersOf({ ...model, ParticleEmitters2: giving }, loop, frames / rate, place),
    ...rareEmitters(model, played, giving, place),
  ];
  const animation = sampleAnimation({
    loop,
    nodes: model.Nodes,
    bones: sets.list,
    stepped: [...keyed, ...poses].filter((value) => isStepped(value, start)),
    looks: looks.texels,
    look: (moment, into) => looks.write(moment, into),
  });
  const geosets = shownOf(found, animation);
  const links = linksOf(model, loop);
  const effects = (model.ParticleEmitterPopcorns ?? []).length > 0;
  return settled({
    geosets,
    links,
    emitters: emitters.map((each) => ({ ...each, reach: emittedReach(each, animation) })),
    effects,
    animation,
    loop,
  });
}

// The geosets of the most detailed level that have layers, with the bones and looks they go by put in `sets` and `looks`. What the
// sequence that starts at a moment never shows of them is left out: it does not count for how long the loop is.
function geosetsOf(model: ParsedModel, start: Moment, sets: BoneSets, looks: Looks): MapGeoset[] {
  const finest = finestOf(model);
  return model.Geosets.flatMap((geoset, index) => {
    const material = model.Materials[geoset.MaterialID];
    if (!finest[index] || !material) return [];
    const own = lookOfGeoset(model, index);
    if (own.most(start) < seen) return [];
    const layers = layersOf(material.Layers, model.Textures, material.Shader).filter(
      ({ source }) => mostOf(source.Alpha, start, 1) >= seen,
    );
    if (layers.length === 0) return [];
    const look = looks.place(own, 1);
    const count = geoset.Vertices.length / 3;
    const sized = geoset.TVertices.filter((set) => set.length === count * 2);
    const tangents = layers.some((layer) => layer.hd) && geoset.Tangents?.length === count * 4;
    const drawn: MapGeoset = {
      positions: Float32Array.from(geoset.Vertices),
      normals: normalsOf(geoset),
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
        look: looks.place(lookOfLayer(model, layer), layerTexels),
        pages: pagesOf(model, layer),
      })),
    };
    return [drawn];
  });
}

// How long a loop is until all that moves in it is as it was, and how: the nodes with these numbers, `keyed`, what else its file may
// key, and the emitters, of which those that give all at once do so each time their sequence comes round, whether they change or not.
function wholeOf(
  model: ParsedModel,
  loop: Loop,
  nodes: ReturnType<typeof withParents>,
  keyed: unknown[],
  giving: readonly ParsedEmitter[],
): ReturnType<typeof loopOver> {
  const start = momentIn(loop, 0);
  const { own, globals } = motionOf(model.Nodes, nodes, start);
  const bursting = giving.filter(({ Squirt }) => Squirt).map(({ EmissionRate }) => EmissionRate);
  const moving = [...keyed.filter((value) => changes(value, start)), ...bursting].map(globalOf);
  for (const global of moving) if (global !== null) globals.add(global);
  const plays = own || moving.includes(null) || globals.size === 0;
  const length = loop.hold === null ? loop.to - loop.from : 0;
  return loopOver(plays ? length : null, loop.globals, globals, longestFor(giving, start));
}

// The geosets that an animation ever shows, with the layers it does.
function shownOf(found: readonly MapGeoset[], animation: Animation): MapGeoset[] {
  return found.flatMap((geoset) => {
    const layers = geoset.layers.filter(({ look }) =>
      alphasOf(animation, geoset.look, look).some((alpha) => alpha >= seen),
    );
    const [first] = layers;
    if (!first) return [];
    const covers = first.blend === blends.none || first.blend === blends.key;
    // One that only comes and goes is whole in each frame that shows it.
    const isWhole = (alpha: number) => alpha < seen || alpha >= full;
    const solid = covers && alphasOf(animation, geoset.look, first.look).every(isWhole);
    return [{ ...geoset, layers, solid }];
  });
}

// How much of a layer is seen in each of an animation's frames: its own alpha is its look's first number, its geoset's the fourth.
function alphasOf({ values, looks }: Animation, geoset: number, layer: number): number[] {
  return Array.from(
    { length: values.length / (looks * 4) },
    (_, frame) =>
      (values[(frame * looks + geoset) * 4 + 3] ?? 0) * (values[(frame * looks + layer) * 4] ?? 0),
  );
}

/** What the view draws of a model's file in a pose; null when it cannot be read. */
export function modelOf(
  bytes: Uint8Array,
  pose: Pose = [],
  mode: GraphicsMode = "de",
): MapModel | null {
  try {
    return mapModel(readModel(bytes), pose, mode);
  } catch {
    return null;
  }
}
