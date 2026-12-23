/**
 * The copies of each model the view draws together (an instanced draw): a placed thing's place, tint, team colour and
 * number, a cliff's tile and level, or a piece of shore. Each copy is `instanceFloats` numbers: its matrix (16, in columns),
 * its tint (3), its team colour (3) and its number (1). A cliff has no team and cannot be picked: it has the bottom left
 * corner of the block of the dark it takes its shade from (see dark.ts) and its place among its model's copies instead.
 */
import { mat4 } from "gl-matrix";
import {
  groundRules,
  type PlacedThing,
  type Scene,
  type ShoreLook,
  type ThingKind,
} from "../../bridge/index.ts";
import type { ModelLink, Pose } from "../model/model.ts";
import type { ShorePiece } from "../shore.ts";
import { rgb, teamColor } from "./color.ts";
import { blockTiles } from "./dark.ts";

const { tileSize } = groundRules;

export const instanceFloats = 23;

/** One model's copies. */
export type Batch = {
  key: string;
  model: string;
  /** The texture the model's replaceable texture takes (a cliff type's, a tree's), or null. */
  texture: string | null;
  /** Whether the copies are cliffs, whose vertices stand on the ground beneath them. */
  cliff: boolean;
  /** What the copies do: stand, in the animation with some words beside, or lie dead. */
  pose: Pose;
  /** Whether Classic's model is drawn whatever the mode (see models.ts). */
  classic: boolean;
  /** What the copies are, for the view's layers; null for the terrain's own, cliffs and shore. */
  kind: ThingKind | null;
  instances: Float32Array;
  count: number;
  /** The things' numbers, in the order of their copies. */
  numbers: number[];
};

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
 * The cliff and ramp models, each at its tile's bottom-left corner and its lowest cliff level, turned a quarter
 * clockwise (as HiveWE has the game's cliff models), in its cliff type's texture.
 */
export function cliffBatches(scene: Scene): Batch[] {
  const groups = new Map<string, Scene["cliffs"]>();
  for (const piece of scene.cliffs) {
    const key = `${piece.model}|${piece.cliffType}`;
    const group = groups.get(key);
    if (group) group.push(piece);
    else groups.set(key, [piece]);
  }
  return [...groups].map(([key, pieces]) => {
    const instances = new Float32Array(pieces.length * instanceFloats);
    pieces.forEach((piece, index) => {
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
      write(instances, index, matrix, 0xffffff, shade, index);
    });
    const first = pieces[0];
    return {
      key,
      model: first?.model ?? "",
      texture: scene.cliffTextures[first?.cliffType ?? 0] ?? null,
      cliff: true,
      pose: [],
      classic: false,
      kind: null,
      instances,
      count: pieces.length,
      numbers: pieces.map(() => 0),
    };
  });
}

/** The models along the water's shore, a batch per model; none for water without them. */
export function shoreBatches(shore: ShoreLook | null, pieces: readonly ShorePiece[]): Batch[] {
  if (!shore) return [];
  const groups = new Map<string, ShorePiece[]>();
  for (const piece of pieces) {
    const model = shore[piece.kind];
    const group = groups.get(model);
    if (group) group.push(piece);
    else groups.set(model, [piece]);
  }
  return [...groups].map(([model, group]) => {
    const instances = new Float32Array(group.length * instanceFloats);
    group.forEach(({ x, y, z, turns }, index) => {
      const matrix = mat4.fromTranslation(mat4.create(), [x, y, z]);
      mat4.rotateZ(matrix, matrix, (turns * Math.PI) / 2);
      // By its tile, so that a piece's particles keep their places whatever others there are.
      const tile = (at: number) => Math.floor(at / tileSize) & 1023;
      write(instances, index, matrix, 0xffffff, [0, 0, 0], tile(x) * 1024 + tile(y));
    });
    return {
      key: `shore|${model}`,
      model,
      texture: null,
      cliff: false,
      pose: [],
      classic: false,
      kind: null,
      instances,
      count: group.length,
      numbers: group.map(() => 0),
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

/** The placed things with a model, grouped by what one batch can draw, in order; markers left out. */
export function byModel(things: readonly PlacedThing[]): Map<string, PlacedThing[]> {
  const groups = new Map<string, PlacedThing[]>();
  for (const thing of things) {
    if (!thing.model) continue;
    const { model, texture, dead, animation } = thing;
    const key = [model, texture ?? "", dead, animation].join("|");
    const group = groups.get(key);
    if (group) group.push(thing);
    else groups.set(key, [thing]);
  }
  return groups;
}

/** The placed things with a model, a batch per model, texture and pose. */
export function thingBatches(things: readonly PlacedThing[]): Batch[] {
  return [...byModel(things)].map(([key, group]) => {
    const instances = new Float32Array(group.length * instanceFloats);
    group.forEach((thing, index) => {
      write(
        instances,
        index,
        instanceMatrix(thing),
        thing.tint,
        teamColor(thing.player),
        thing.number,
      );
    });
    return {
      key,
      model: group[0]?.model ?? "",
      texture: group[0]?.texture ?? null,
      cliff: false,
      pose: group[0]?.dead ? "death" : (group[0]?.animation ?? "").split(" ").filter(Boolean),
      classic: false,
      kind: group[0]?.kind ?? null,
      instances,
      count: group.length,
      numbers: group.map((thing) => thing.number),
    };
  });
}

/**
 * The batch of a model that a batch's model brings along: one with each of its copies, where the link says. What a dead thing
 * brings keeps still as it starts, as a dead gate's broken doors stand (seen in 3.0.1).
 */
export function linkedBatch(batch: Batch, { path, matrix }: ModelLink): Batch {
  const instances = batch.instances.slice();
  for (let copy = 0; copy < batch.count; copy++) {
    const own = instances.subarray(copy * instanceFloats, copy * instanceFloats + 16);
    mat4.multiply(own, own, matrix);
  }
  const pose = batch.pose === "death" ? "still" : batch.pose;
  return { ...batch, key: `${batch.key}|${path}`, model: path, pose, instances };
}

/** A marker's colour by what it marks, red, green and blue from 0 to 1. */
export function markerColor(kind: ThingKind): [number, number, number] {
  switch (kind) {
    case "startLocation":
      return [1, 0.85, 0.2];
    case "item":
      return [0.3, 0.9, 1];
    case "destructable":
    case "doodad":
      return [0.6, 0.85, 0.4];
    default:
      return [1, 0.35, 0.35];
  }
}
