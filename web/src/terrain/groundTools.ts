/** What the tools for the ground, the cliffs and the water do, and what a brush covers. */
import { type Brush, type GroundTool, groundRules, type Scene } from "../bridge/index.ts";
import type { Outline } from "../mapView/index.ts";

/** The groups of tools that work with a brush. */
export type BrushGroup = "ground" | "cliffs" | "water";

/** Each group's tools, in the order they are offered. */
export const groupTools: Record<BrushGroup, readonly GroundTool[]> = {
  ground: [
    "paint",
    "raise",
    "lower",
    "plateau",
    "smooth",
    "roughen",
    "noise",
    "blight",
    "blightRemove",
    "boundary",
    "boundaryRemove",
  ],
  cliffs: ["cliffUpTwo", "cliffUp", "cliffDown", "cliffDownTwo", "cliffLevel", "ramp"],
  water: ["shallowWater", "deepWater"],
};

type Facts = {
  /** The tool it turns into while Shift is held, as World Editor's brushes do. */
  withShift?: GroundTool;
  /** Whether the brush's strength is how far it moves the ground. */
  strength?: boolean;
  /** Whether it can give the ground a tile besides. */
  tile?: boolean;
};

export const groundTools: Record<GroundTool, Facts> = {
  paint: {},
  raise: { withShift: "lower", strength: true, tile: true },
  lower: { withShift: "raise", strength: true, tile: true },
  plateau: { tile: true },
  smooth: { withShift: "roughen", tile: true },
  roughen: { withShift: "smooth", tile: true },
  noise: { strength: true, tile: true },
  blight: { withShift: "blightRemove" },
  blightRemove: { withShift: "blight" },
  boundary: { withShift: "boundaryRemove" },
  boundaryRemove: { withShift: "boundary" },
  cliffUpTwo: { withShift: "cliffDownTwo", tile: true },
  cliffUp: { withShift: "cliffDown", tile: true },
  cliffDown: { withShift: "cliffUp", tile: true },
  cliffDownTwo: { withShift: "cliffUpTwo", tile: true },
  cliffLevel: { tile: true },
  ramp: { tile: true },
  shallowWater: { tile: true },
  deepWater: { tile: true },
};

/**
 * What a brush covers at a point of the map: the squares around its corners, those at most size − 1 from the nearest one, or
 * as many columns and rows for a square brush. A ramp goes on the tile there, whatever the brush.
 */
export function brushOutline(
  { shape, size }: Pick<Brush, "shape" | "size">,
  tool: GroundTool,
  [x, y]: readonly [number, number],
  { left, bottom }: Pick<Scene, "left" | "bottom">,
): Outline {
  const { tileSize } = groundRules;
  const [column, row] = [(x - left) / tileSize, (y - bottom) / tileSize];
  const at = (right: number, up: number) =>
    [left + right * tileSize, bottom + up * tileSize] as const;
  if (tool === "ramp") {
    const [west, south] = [Math.floor(column), Math.floor(row)];
    return rectangle([...at(west, south), ...at(west + 1, south + 1)]);
  }
  const [middle, level] = [Math.round(column), Math.round(row)];
  const reach = size - 1;
  if (shape === "square") {
    const wide = reach + 0.5;
    return rectangle([...at(middle - wide, level - wide), ...at(middle + wide, level + wide)]);
  }
  // Up the right side, a step at each row, and down the left.
  const steps = Array.from({ length: 2 * reach + 1 }, (_, index) => {
    const up = index - reach;
    const wide = Math.floor(Math.sqrt(reach ** 2 - up ** 2)) + 0.5;
    return [[wide, up - 0.5] as const, [wide, up + 0.5] as const];
  }).flat();
  return [
    ...steps.map(([wide, up]) => at(middle + wide, level + up)),
    ...steps.reverse().map(([wide, up]) => at(middle - wide, level + up)),
  ];
}

export function rectangle([left, bottom, right, top]: readonly [
  left: number,
  bottom: number,
  right: number,
  top: number,
]): Outline {
  return [
    [left, bottom],
    [right, bottom],
    [right, top],
    [left, top],
  ];
}

export function circle([x, y]: readonly [number, number], radius: number, steps = 16): Outline {
  return Array.from({ length: steps }, (_, at) => {
    const angle = (at / steps) * Math.PI * 2;
    return [x + Math.cos(angle) * radius, y + Math.sin(angle) * radius] as const;
  });
}
