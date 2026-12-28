/** What there is to draw of a map, and how an edit of the map comes into it. */
import {
  type CliffPatch,
  type PathingPatch,
  type PlacedThing,
  pathingRules,
  type RegionMark,
  type Scene,
  type SceneLights,
  type TerrainChanges,
  toBytes,
} from "../bridge/index.ts";
import type { Layers } from "./layers.ts";
import { groundAt, type Patch, patchTerrain, surfaceAt, type Terrain } from "./terrain.ts";

const { cellSize, notWalkable, notFloatable } = pathingRules;

/** The map's pathing (`/terrain/pathing`): a byte a cell, row by row from the bottom left, its bits `pathingRules`'. */
export type PathingCells = { columns: number; rows: number; cells: Uint8Array };

/** A region or a camera, by its number. */
export type Mark = { kind: "region" | "camera"; number: number };

/** Where a region lies, and its colour. */
export type RegionShape = Pick<
  RegionMark,
  "number" | "color" | "left" | "bottom" | "right" | "top"
>;

/** A line that goes on from point to point over the ground and back to the first. */
export type Outline = readonly (readonly [x: number, y: number])[];

/**
 * What there is to draw. The map view has the only one and changes it, so a renderer made anew after a lost graphics
 * context draws what the one before did.
 */
export type Shown = {
  scene: Scene;
  terrain: Terrain;
  /** The placed things by their numbers. */
  things: Map<number, PlacedThing>;
  layers: Layers;
  /** The lights at the hour that shows; null for those at noon, which the scene has. */
  lights: SceneLights | null;
  /** The pathing's cells; null while they are not there. */
  pathing: PathingCells | null;
  /** The numbers of the things that do not show, though they are on the map. */
  hidden: ReadonlySet<number>;
  /** The numbers of the things with a selection circle around them. */
  chosen: readonly number[];
  /** Whether those circles are faint. */
  faint: boolean;
  /** The regions and cameras that stand out, as they are chosen. */
  marked: readonly Mark[];
  /** Things that are not on the map, half see-through: what a click would put down. */
  ghosts: readonly PlacedThing[];
  /** Regions as they are drawn or dragged, each in place of the one on the map with its number. */
  drafts: readonly RegionShape[];
  /** White lines on the ground: what a brush covers. */
  outlines: readonly Outline[];
};

/** What an edit changed of what there is to draw. */
export type Changed = {
  /** What of the ground: some of it, or all. */
  ground: Patch | "all" | null;
  cliffs: boolean;
  things: boolean;
  /** The regions and the cameras. */
  marks: boolean;
  pathing: boolean;
};

/** How high what shows is at a point of the map: the ground, or the water over it. */
export function heightAt(
  { terrain, layers }: Pick<Shown, "terrain" | "layers">,
  x: number,
  y: number,
): number {
  return (layers.water ? surfaceAt : groundAt)(terrain, x, y);
}

/** Whether ships float at a point and nothing walks, as the core has it (PlacedUnits.cs). */
export function onlyShipsAt(
  { terrain, pathing }: Pick<Shown, "terrain" | "pathing">,
  x: number,
  y: number,
): boolean {
  if (!pathing) return false;
  const column = Math.floor((x - terrain.left) / cellSize);
  const row = Math.floor((y - terrain.bottom) / cellSize);
  if (column < 0 || column >= pathing.columns || row < 0 || row >= pathing.rows) return false;
  const cell = pathing.cells[row * pathing.columns + column] ?? 0;
  return (cell & (notWalkable | notFloatable)) === notWalkable;
}

export function byNumber(things: Iterable<PlacedThing>): Map<number, PlacedThing> {
  return new Map([...things].map((thing) => [thing.number, thing]));
}

/** Takes over what the core says an edit changed; it says nothing of a whole new scene, which `MapView.show` takes. */
export function takeOver(shown: Shown, changes: TerrainChanges): Changed {
  const { scene, terrain, pathing } = shown;
  const { ground, cliffs, regions, cameras, things, gone } = changes;
  const changed: Changed = {
    ground: ground === null ? null : patchTerrain(terrain, toBytes(ground)),
    cliffs: cliffs !== null,
    things: things.length > 0 || gone.length > 0,
    marks: regions !== null || cameras !== null,
    pathing: pathing !== null && changes.pathing !== null,
  };
  shown.scene = {
    ...scene,
    cliffs: cliffs ? withPieces(scene.cliffs, cliffs) : scene.cliffs,
    regions: regions ?? scene.regions,
    cameras: cameras ?? scene.cameras,
  };
  for (const number of gone) shown.things.delete(number);
  for (const thing of things) shown.things.set(thing.number, thing);
  if (pathing && changes.pathing) writeCells(pathing, changes.pathing);
  return changed;
}

/** The pieces with those of a patch in place of all whose first tile lies there. */
function withPieces(all: Scene["cliffs"], patch: CliffPatch): Scene["cliffs"] {
  const { left, bottom, right, top, pieces } = patch;
  const there = ({ column, row }: Scene["cliffs"][number]) =>
    column >= left && column <= right && row >= bottom && row <= top;
  return [...all.filter((piece) => !there(piece)), ...pieces];
}

function writeCells(pathing: PathingCells, patch: PathingPatch): void {
  const cells = new Uint8Array(toBytes(patch.cells));
  for (let row = 0; row < patch.rows; row++) {
    const from = cells.subarray(row * patch.columns, (row + 1) * patch.columns);
    pathing.cells.set(from, (patch.bottom + row) * pathing.columns + patch.left);
  }
}
