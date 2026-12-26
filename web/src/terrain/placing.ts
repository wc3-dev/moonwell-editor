/**
 * Where a new thing goes and how it stands there, before it is placed: on the grid when its type has a pathing texture,
 * turned and scaled by chance as World Editor does it, one of them or a brush of them.
 */
import {
  type Brush,
  type MapRect,
  type PlacedThing,
  type PlaceSpot,
  type PlaceType,
  thingRules,
} from "../bridge/index.ts";

/** How a new doodad gets its size: the one set, or one by chance between its type's least and most. */
export type Scaling = "set" | "all" | "width" | "height" | "each";

/** How new things are to stand. */
export type Standing = {
  /** Which way they face, in degrees, unless that is left to chance. */
  facing: number;
  randomFacing: boolean;
  scaling: Scaling;
  /** The scale along the axes that chance does not have. */
  scale: number;
  /** The variation; null for one by chance. */
  variation: number | null;
};

/** A place for a new thing, with nothing left to chance. */
export type Spot = Required<PlaceSpot> & { variation: number };

/** What gives numbers from 0 up to 1. */
type Random = () => number;

const { grid } = thingRules;

/**
 * Where a thing with a pathing texture of `across` by `up` cells stands when it is put at a point, as the core has it: on
 * the lines of the grid, or between them along an axis with an odd number of its squares.
 */
export function snapped(
  [x, y]: readonly [number, number],
  [across, up]: readonly [number, number],
  facing: number,
): [number, number] {
  if (across === 0 || up === 0) return [x, y];
  // A texture lies turned a quarter at 0 and 180 degrees.
  const [wide, high] = Math.round(facing / 90) % 2 === 0 ? [up, across] : [across, up];
  const near = (at: number, cells: number) =>
    Math.floor(cells / 2) % 2 === 1
      ? Math.floor(at / grid) * grid + grid / 2
      : Math.round(at / grid) * grid;
  return [near(x, wide), near(y, high)];
}

/** How a new thing of a type stands at a point. */
export function spotAt(
  type: PlaceType,
  standing: Standing,
  at: readonly [number, number],
  random: Random = Math.random,
): Spot {
  const { scaling, scale } = standing;
  const chosen = standing.randomFacing ? Math.floor(random() * 360) : standing.facing;
  const facing = type.fixedFacing >= 0 ? type.fixedFacing : chosen;
  const some = () => type.leastScale + random() * (type.mostScale - type.leastScale);
  const [one, two, three] = [some(), some(), some()];
  const scales: Record<Scaling, [number, number, number]> = {
    set: [scale, scale, scale],
    all: [one, one, one],
    width: [one, one, scale],
    height: [scale, scale, one],
    each: [one, two, three],
  };
  const [scaleX, scaleY, scaleZ] = scales[scaling];
  const last = Math.max(type.samples.length - 1, 0);
  const variation = Math.min(standing.variation ?? Math.floor(random() * (last + 1)), last);
  const [x, y] = snapped(at, [type.cellsX, type.cellsY], facing);
  return { x, y, facing, scaleX, scaleY, scaleZ, variation };
}

/**
 * How far from its middle a round brush puts things, in steps. It gives as many as World Editor's sizes 2, 3, 5 and 8 do:
 * 7, 15, 57 and 183 (counted in maps it saved, 3.0.1).
 */
const farthest = (reach: number) => 1.1 * reach + 0.03;

/**
 * The things a brush puts down at a point, as World Editor's: one for size 1 and for a type that keeps to no grid, else a grid of
 * them, as close as the type's pathing textures go. Every other row of a round brush is half a step off.
 */
export function spotsUnder(
  type: PlaceType,
  standing: Standing,
  [x, y]: readonly [number, number],
  { shape, size }: Pick<Brush, "shape" | "size">,
  random: Random = Math.random,
): Spot[] {
  const step = Math.max(type.cellsX, type.cellsY) * (grid / 2);
  if (size <= 1 || step === 0) return [spotAt(type, standing, [x, y], random)];
  const reach = size - 1;
  const spots: Spot[] = [];
  for (let row = -reach; row <= reach; row++) {
    for (let column = -reach; column <= reach; column++) {
      const across = shape === "circle" && row % 2 !== 0 ? column - 0.5 : column;
      if (shape === "circle" && Math.hypot(across, row) > farthest(reach)) continue;
      spots.push(spotAt(type, standing, [x + across * step, y + row * step], random));
    }
  }
  return spots;
}

/** The thing a spot makes, as the view draws it; `ground` is the ground's height there. Null for a type that shows nothing. */
export function ghostOf(type: PlaceType, spot: Spot, ground: number): PlacedThing | null {
  const sample = type.samples[spot.variation] ?? type.samples[0];
  if (!sample) return null;
  return {
    ...sample,
    x: spot.x,
    y: spot.y,
    z: ground + sample.z,
    facing: (spot.facing * Math.PI) / 180,
    scaleX: sample.scaleX * spot.scaleX,
    scaleY: sample.scaleY * spot.scaleY,
    scaleZ: sample.scaleZ * spot.scaleZ,
  };
}

/** Chance that comes out the same each time from the same seed, so what follows the mouse does not flicker. */
export function seeded(seed: number): Random {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let mixed = Math.imul(state ^ (state >>> 15), state | 1);
    mixed ^= mixed + Math.imul(mixed ^ (mixed >>> 7), mixed | 61);
    return ((mixed ^ (mixed >>> 14)) >>> 0) / 4294967296;
  };
}

/** Whether a spot is on the map: the core places nothing off it. */
export const isOn = ({ left, bottom, right, top }: MapRect, { x, y }: Spot): boolean =>
  x >= left && x <= right && y >= bottom && y <= top;

/** Whether a thing of a type would stand on one of those already put down. */
export function crowded(type: PlaceType, spots: readonly Spot[], { x, y }: Spot): boolean {
  const apart = Math.max(grid, Math.max(type.cellsX, type.cellsY) * (grid / 2));
  return spots.some((each) => Math.max(Math.abs(each.x - x), Math.abs(each.y - y)) < apart);
}
