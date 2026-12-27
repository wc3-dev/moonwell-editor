/**
 * The copies of each model the view draws together (an instanced draw): a placed thing's place, tint, team colour and
 * number, a cliff's tile and level, or a piece of shore. Each copy is `instanceFloats` numbers: its matrix (16, in columns),
 * its tint (3), its team colour (3) and its number (1). A cliff has no team and cannot be picked: it has the bottom left
 * corner of the block of the dark it takes its shade from (see dark.ts) and its place among its model's copies instead.
 */
import { mat4 } from "gl-matrix";
import {
  type CliffPiece,
  groundRules,
  type PlacedThing,
  type Scene,
  type ShoreLook,
  type ThingKind,
  thingRules,
} from "../../bridge/index.ts";
import type { ModelLink, Pose } from "../model/model.ts";
import type { ShorePiece } from "../shore.ts";
import { rgb, teamColor } from "./color.ts";
import { blockTiles } from "./dark.ts";

const { tileSize } = groundRules;

export const instanceFloats = 23;

/** One model's copies. */
export type Batch = {
  /** What is loaded for it: two with the same key differ only in their copies. */
  key: string;
  model: string;
  /** The texture the model's replaceable texture takes (a cliff type's, a tree's), or null. */
  texture: string | null;
  /** Whether the copies are cliffs, whose vertices stand on the ground beneath them. */
  cliff: boolean;
  /** What the copies do: stand, in the animation with some words beside, or lie dead. */
  pose: Pose;
  /** The name of the animation that the pose is the number of, by which another file's is found. */
  animation?: string | undefined;
  /** Whether Classic's model is drawn whatever the mode (see models.ts). */
  classic: boolean;
  /** What the copies are, for the view's layers; null for the terrain's own, cliffs and shore. */
  kind: ThingKind | null;
  /** Whether the user has hidden its things, which only the map's picture shows then. */
  hidden?: boolean;
  instances: Float32Array;
  count: number;
  /** The placed things the copies are, in their order; none for the terrain's own. */
  things: readonly PlacedThing[];
  /** The pieces of cliff they are, null where one has gone; none for the rest. */
  pieces: readonly (CliffPiece | null)[];
};

/** Batches by their keys. */
const byKey = (batches: readonly Batch[]) => new Map(batches.map((batch) => [batch.key, batch]));

const sameList = <Of>(one: readonly Of[], other: readonly Of[]) =>
  one.length === other.length && one.every((each, at) => each === other[at]);

/**
 * The numbers of a batch's copies, one for each of `now`. Those of what is where it was in the batch before are taken over, and
 * `lay` writes the rest. What is null has none: no view sees it.
 */
function laid<Of>(
  now: readonly (Of | null)[],
  before: readonly (Of | null)[],
  had: Float32Array | undefined,
  lay: (floats: Float32Array, at: number, one: Of) => void,
): Float32Array {
  const floats = new Float32Array(now.length * instanceFloats);
  if (had) floats.set(had.subarray(0, floats.length));
  now.forEach((one, at) => {
    if (had && at < before.length && before[at] === one) return;
    if (one === null) floats.fill(Number.NaN, at * instanceFloats, (at + 1) * instanceFloats);
    else lay(floats, at, one);
  });
  return floats;
}

function write(
  floats: Float32Array,
  at: number,
  matrix: mat4,
  tint: number,
  team: [number, number, number],
  number: number,
): void {
  const base = at * instanceFloats;
  floats.set(matrix, base);
  floats.set(rgb(tint), base + 16);
  floats.set(team, base + 19);
  floats[base + 22] = number;
}

/**
 * A batch's pieces after an edit. One that stays keeps its place, and a new one gets that of one that has gone: so only what is
 * new is written and lit.
 */
function settled(
  before: readonly (CliffPiece | null)[],
  now: readonly CliffPiece[],
): (CliffPiece | null)[] {
  const fresh = new Set(now);
  const places = before.map((piece) => (piece && fresh.delete(piece) ? piece : null));
  const rest = [...fresh];
  return [...places.map((piece) => piece ?? rest.pop() ?? null), ...rest];
}

/**
 * The cliff and ramp models, each at its tile's bottom-left corner and its lowest cliff level, turned a quarter
 * clockwise (as HiveWE has the game's cliff models), in its cliff type's texture.
 * @param old Those there were before: one stays while all of its pieces do.
 */
export function cliffBatches(
  scene: Pick<Scene, "left" | "bottom" | "cliffs" | "cliffTextures">,
  old: readonly Batch[] = [],
): Batch[] {
  const lay = (floats: Float32Array, at: number, piece: CliffPiece) => {
    const matrix = mat4.fromTranslation(mat4.create(), [
      scene.left + piece.column * tileSize,
      scene.bottom + piece.row * tileSize,
      piece.baseZ,
    ]);
    mat4.rotateZ(matrix, matrix, -Math.PI / 2);
    // All of it takes its shade from the block its middle is in, a ramp's side that lies over two the upper or right.
    const block = (from: number, tile: number, tiles: number) =>
      from + Math.floor((tile + tiles / 2) / blockTiles) * blockTiles * tileSize;
    const shade: [number, number, number] = [
      block(scene.left, piece.column, piece.across),
      block(scene.bottom, piece.row, piece.up),
      0,
    ];
    write(floats, at, matrix, 0xffffff, shade, at);
  };
  const before = byKey(old);
  // By texture, which several types can have, and then by model: a key for every piece would take longer than all the rest.
  const textures = new Map<string, Map<string, CliffPiece[]>>();
  for (const piece of scene.cliffs) {
    const texture = scene.cliffTextures[piece.cliffType] ?? "";
    const models = textures.get(texture) ?? new Map<string, CliffPiece[]>();
    textures.set(texture, models);
    const group = models.get(piece.model);
    if (group) group.push(piece);
    else models.set(piece.model, [piece]);
  }
  return [...textures].flatMap(([texture, models]) =>
    [...models].map(([model, group]): Batch => {
      const key = `cliff|${model}|${texture}`;
      const had = before.get(key);
      const pieces = settled(had?.pieces ?? [], group);
      if (had && sameList(had.pieces, pieces)) return had;
      return {
        key,
        model,
        texture,
        cliff: true,
        pose: [],
        classic: false,
        kind: null,
        instances: laid(pieces, had?.pieces ?? [], had?.instances, lay),
        count: pieces.length,
        things: [],
        pieces,
      };
    }),
  );
}

/** Whether two lists have the same numbers. */
export function sameNumbers(one: Float32Array, other: Float32Array): boolean {
  return one.length === other.length && one.every((value, at) => value === other[at]);
}

/**
 * The models along the water's shore, a batch per model; none for water without them.
 * @param old Those there were before: one stays while its copies are the same.
 */
export function shoreBatches(
  shore: ShoreLook | null,
  pieces: readonly ShorePiece[],
  old: readonly Batch[] = [],
): Batch[] {
  if (!shore) return [];
  const groups = new Map<string, ShorePiece[]>();
  for (const piece of pieces) {
    const model = shore[piece.kind];
    const group = groups.get(model);
    if (group) group.push(piece);
    else groups.set(model, [piece]);
  }
  const before = byKey(old);
  return [...groups].map(([model, group]): Batch => {
    const key = `shore|${model}`;
    const instances = new Float32Array(group.length * instanceFloats);
    group.forEach(({ x, y, z, turns }, index) => {
      const matrix = mat4.fromTranslation(mat4.create(), [x, y, z]);
      mat4.rotateZ(matrix, matrix, (turns * Math.PI) / 2);
      // By its tile, so that a piece's particles keep their places whatever others there are.
      const tile = (at: number) => Math.floor(at / tileSize) & 1023;
      write(instances, index, matrix, 0xffffff, [0, 0, 0], tile(x) * 1024 + tile(y));
    });
    const had = before.get(key);
    if (had && sameNumbers(had.instances, instances)) return had;
    return {
      key,
      model,
      texture: null,
      cliff: false,
      pose: [],
      classic: false,
      kind: null,
      instances,
      count: group.length,
      things: [],
      pieces: [],
    };
  });
}

/** Where a placed thing's model goes: moved to its place, turned to its facing, then about its own y and x, scaled. */
export function instanceMatrix(thing: PlacedThing): mat4 {
  const matrix = mat4.fromTranslation(mat4.create(), [thing.x, thing.y, thing.z]);
  mat4.rotateZ(matrix, matrix, thing.facing);
  mat4.rotateY(matrix, matrix, thing.pitch);
  mat4.rotateX(matrix, matrix, thing.roll);
  return mat4.scale(matrix, matrix, [thing.scaleX, thing.scaleY, thing.scaleZ]);
}

// Each thing's key: an edit asks for that of every thing on the map.
const keys = new WeakMap<PlacedThing, string>();

/** What a batch of things with one's model has as its key: what it draws of them is the same but for where they stand. */
export function keyOf(thing: PlacedThing): string {
  let key = keys.get(thing);
  if (key === undefined) {
    const { kind, model, texture, dead, animation } = thing;
    key = [kind, model, texture ?? "", dead, animation].join("|");
    keys.set(thing, key);
  }
  return key;
}

/** What a thing does on the map: it lies dead, or stands in its own animation. */
export const poseOf = ({ dead, animation }: Pick<PlacedThing, "dead" | "animation">): Pose =>
  dead ? "death" : animation.split(" ").filter(Boolean);

const helpers = new WeakMap<PlacedThing, PlacedThing>();

/** World Editor's box in the place of a thing that shows nothing itself. A thing has the same one each time. */
export function helperOf(thing: PlacedThing): PlacedThing {
  let helper = helpers.get(thing);
  if (!helper) {
    const plain = { texture: null, tint: 0xffffff, dead: false, animation: "" };
    helper = { ...thing, ...plain, model: thingRules.unknownModel };
    helpers.set(thing, helper);
  }
  return helper;
}

const none: ReadonlySet<number> = new Set();

/** The placed things grouped by what one batch can draw, in order; those that are hidden by themselves. */
export function byModel(
  things: readonly PlacedThing[],
  hidden: ReadonlySet<number> = none,
): Map<string, PlacedThing[]> {
  const groups = new Map<string, PlacedThing[]>();
  for (const thing of things) {
    const key = hidden.has(thing.number) ? `${keyOf(thing)}|hidden` : keyOf(thing);
    const group = groups.get(key);
    if (group) group.push(thing);
    else groups.set(key, [thing]);
  }
  return groups;
}

/**
 * The placed things, a batch per kind, model, texture and pose.
 * @param old Those there were before: one stays while all of its things do.
 * @param hidden The numbers of the things that do not show.
 */
export function thingBatches(
  things: readonly PlacedThing[],
  old: readonly Batch[] = [],
  hidden: ReadonlySet<number> = none,
): Batch[] {
  const before = byKey(old);
  const lay = (floats: Float32Array, at: number, thing: PlacedThing) => {
    const { tint, player, number } = thing;
    write(floats, at, instanceMatrix(thing), tint, teamColor(player), number);
  };
  return [...byModel(things, hidden)].map(([key, group]) => {
    const had = before.get(key);
    if (had && sameList(had.things, group)) return had;
    const instances = laid(group, had?.things ?? [], had?.instances, lay);
    return {
      key,
      model: group[0]?.model ?? "",
      texture: group[0]?.texture ?? null,
      cliff: false,
      pose: group[0] ? poseOf(group[0]) : [],
      classic: false,
      kind: group[0]?.kind ?? null,
      hidden: hidden.has(group[0]?.number ?? 0),
      instances,
      count: group.length,
      things: group,
      pieces: [],
    };
  });
}

/**
 * A model by itself, standing in the middle, in a team's colour: `texture` is what its replaceable texture takes, and `animation`
 * the name of the one that the pose is the number of.
 */
export function singleBatch(
  model: string,
  texture: string | null,
  pose: Pose,
  team: [number, number, number],
  animation?: string,
): Batch {
  const instances = new Float32Array(instanceFloats);
  // The first number, with which the animation starts at its beginning.
  write(instances, 0, mat4.create(), 0xffffff, team, 0);
  return {
    key: JSON.stringify([model, texture, pose]),
    model,
    texture,
    cliff: false,
    pose,
    animation,
    classic: false,
    kind: null,
    instances,
    count: 1,
    things: [],
    pieces: [],
  };
}

/**
 * The batch of a model that a batch's model brings along: one with each of its copies, where the link says. What a dead thing
 * brings keeps still as it starts, as a dead gate's broken doors stand (seen in 3.0.1). An animation's number is its own
 * model's, so beside it what it brings stands.
 */
export function linkedBatch(batch: Batch, { path, matrix }: ModelLink): Batch {
  const instances = batch.instances.slice();
  for (let copy = 0; copy < batch.count; copy++) {
    const own = instances.subarray(copy * instanceFloats, copy * instanceFloats + 16);
    mat4.multiply(own, own, matrix);
  }
  const { pose: own } = batch;
  const chosen = typeof own === "number" || (typeof own === "object" && "name" in own);
  const pose = own === "death" ? "still" : chosen ? [] : own;
  return { ...batch, key: `${batch.key}|${path}`, model: path, pose, instances };
}

/** A batch as Classic draws it, whatever the mode. An animation's number is another one's in Classic's file, but its name is not. */
export function classicBatch(batch: Batch): Batch {
  const { key, pose: own, animation } = batch;
  const named = animation === undefined ? [] : { name: animation };
  const pose = typeof own === "number" ? named : own;
  return { ...batch, key: `${key}|classic`, pose, classic: true };
}
