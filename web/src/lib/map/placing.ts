/**
 * Where and how a new thing stands before it is placed: on the grid when its type has a pathing picture, turned and
 * scaled by chance as World Editor does, one of them or a brush of them, and as the view shows it until the click.
 */
import type { BrushShape, PlaceSpot, PlaceType } from "../bridge.gen.ts";
import { groundAt, type PlacedThing, type Terrain } from "./scene.ts";

/** How a new doodad's scale is picked: the one set, or by chance between its type's least and most. */
export type Scaling = "set" | "all" | "width" | "height" | "each";

/** How new things are to stand. */
export type Standing = {
  /** The facing set, in degrees. */
  facing: number;
  randomFacing: boolean;
  scaling: Scaling;
  /** The scale set, when it is not by chance. */
  scale: number;
  /** The variation set; null for one by chance. */
  variation: number | null;
};

/**
 * Where a thing whose pathing picture is `across` by `up` cells stands when put at `x`, `y`, as the app puts it
 * (TerrainEditor.Snapped): on the 64 grid, 32 off it along an axis with an odd number of 64s; where it is put without
 * a picture.
 */
export function snapped(
  x: number,
  y: number,
  across: number,
  up: number,
  facing: number,
): [number, number] {
  if (across === 0 || up === 0) return [x, y];
  // A picture lies turned a quarter at 0 and 180 degrees.
  const [w, h] = Math.round(facing / 90) % 2 === 0 ? [up, across] : [across, up];
  const near = (at: number, cells: number) =>
    Math.floor(cells / 2) % 2 === 1 ? Math.floor(at / 64) * 64 + 32 : Math.round(at / 64) * 64;
  return [near(x, w), near(y, h)];
}

/** One thing of a type at `x`, `y`, with what is left to chance picked. */
export function spotOf(
  type: PlaceType,
  standing: Standing,
  x: number,
  y: number,
  random: () => number = Math.random,
): Required<PlaceSpot> {
  const facing =
    type.fixedFacing >= 0
      ? type.fixedFacing
      : standing.randomFacing
        ? Math.floor(random() * 360)
        : standing.facing;
  const some = () => type.minScale + random() * (type.maxScale - type.minScale);
  const [first, second] = [some(), some()];
  const scale: Record<Scaling, [number, number, number]> = {
    set: [standing.scale, standing.scale, standing.scale],
    all: [first, first, first],
    width: [first, first, standing.scale],
    height: [standing.scale, standing.scale, first],
    each: [first, second, some()],
  };
  const [scaleX, scaleY, scaleZ] = scale[standing.scaling];
  const count = Math.max(type.samples.length, 1);
  const variation =
    standing.variation === null
      ? Math.floor(random() * count)
      : Math.min(standing.variation, count - 1);
  const [sx, sy] = snapped(x, y, type.cellsX, type.cellsY, facing);
  return { x: sx, y: sy, facing, scaleX, scaleY, scaleZ, variation };
}

/**
 * The things a brush of `size` puts down at `x`, `y`: one for size 1, else one on each cell of a grid under the brush,
 * a little off its middle by chance when the type keeps to no grid.
 */
export function spotsIn(
  type: PlaceType,
  standing: Standing,
  x: number,
  y: number,
  shape: BrushShape,
  size: number,
  random: () => number = Math.random,
): Required<PlaceSpot>[] {
  if (size <= 1) return [spotOf(type, standing, x, y, random)];
  const step = Math.max(128, Math.ceil(Math.max(type.cellsX, type.cellsY) / 4) * 128);
  const reach = size - 1;
  const spots: Required<PlaceSpot>[] = [];
  for (let row = -reach; row <= reach; row++) {
    for (let column = -reach; column <= reach; column++) {
      if (shape === "Circle" && Math.hypot(column, row) > reach + 0.5) continue;
      const off = () => (type.cellsX > 0 ? 0 : (random() - 0.5) * step * 0.6);
      spots.push(spotOf(type, standing, x + column * step + off(), y + row * step + off(), random));
    }
  }
  return spots;
}

/** The thing a spot makes, as the view draws it before it is placed. */
export function ghostOf(type: PlaceType, spot: Required<PlaceSpot>, terrain: Terrain): PlacedThing {
  const sample = type.samples[spot.variation ?? 0] ?? type.samples[0];
  if (!sample) throw new Error("A type has at least one sample.");
  return {
    ...sample,
    x: spot.x,
    y: spot.y,
    z: groundAt(terrain, spot.x, spot.y) + sample.z,
    facing: (spot.facing * Math.PI) / 180,
    scaleX: sample.scaleX * spot.scaleX,
    scaleY: sample.scaleY * spot.scaleY,
    scaleZ: sample.scaleZ * spot.scaleZ,
  };
}

/** Chance that comes out the same each time from the same `seed`, so what follows the mouse does not flicker. */
export function seeded(seed: number): () => number {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let mixed = Math.imul(state ^ (state >>> 15), state | 1);
    mixed ^= mixed + Math.imul(mixed ^ (mixed >>> 7), mixed | 61);
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296;
  };
}

/** Whether two things placed at these spots would stand on each other, so a drag leaves the second out. */
export function crowded(
  type: PlaceType,
  spots: readonly Required<PlaceSpot>[],
  spot: Required<PlaceSpot>,
): boolean {
  const apart = Math.max(64, Math.max(type.cellsX, type.cellsY) * 32);
  return spots.some(
    (each) => Math.max(Math.abs(each.x - spot.x), Math.abs(each.y - spot.y)) < apart,
  );
}
