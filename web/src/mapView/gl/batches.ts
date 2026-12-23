/**
 * The copies of each model the view draws together (an instanced draw): a placed thing's place, tint, team colour and
 * number, or a cliff's tile and level. Each copy is `instanceFloats` numbers: its matrix (16, in columns), its tint
 * (3), its team colour (3) and its number (1). A cliff has no team and cannot be picked: it has the bottom left corner
 * of the block of the dark it takes its shade from (see dark.ts) and its place among its model's copies instead.
 */
import { mat4 } from "gl-matrix";
import { groundRules, type PlacedThing, type Scene, type ThingKind } from "../../bridge/index.ts";
import { byModel, instanceMatrix } from "../models.ts";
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
  /** The copies' variation, which picks the geosets of a model that holds several shapes. */
  variation: number;
  /** What the copies are, for the view's layers; null for cliffs. */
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
      variation: 0,
      kind: null,
      instances,
      count: pieces.length,
      numbers: pieces.map(() => 0),
    };
  });
}

/** The placed things with a model, a batch per model and texture. */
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
      variation: group[0]?.variation ?? 0,
      kind: group[0]?.kind ?? null,
      instances,
      count: group.length,
      numbers: group.map((thing) => thing.number),
    };
  });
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
