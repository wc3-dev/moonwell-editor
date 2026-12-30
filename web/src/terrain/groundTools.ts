/** What the tools for the ground, the cliffs and the water do, and what a brush covers. */
import {
  type Brush,
  type BrushShape,
  type GroundTool,
  groundRules,
  type Scene,
} from "../bridge/index.ts";
import type { Outline } from "../mapView/index.ts";

/** The groups of tools that work with a brush. */
export type BrushGroup = "ground" | "cliffs" | "water";

/**
 * Each group's tools, in the order they are offered. One that has an opposite is offered for both (mdlsvensson, 2026-12-27).
 */
export const groupTools: Record<BrushGroup, readonly GroundTool[]> = {
  ground: ["paint", "raise", "plateau", "smooth", "noise", "blight", "boundary"],
  cliffs: ["cliffUp", "cliffUpTwo", "cliffLevel", "ramp"],
  water: ["shallowWater", "deepWater"],
};

/** The shapes a brush is offered in. Which of the two round ones the ground gets is a setting (`Tools.brush`). */
export type OfferedShape = Exclude<BrushShape, "worldEditorCircle">;

type Facts = {
  /** The tool that undoes what it does, into which it turns while Ctrl is held. */
  opposite?: GroundTool;
  /** Whether it is for the ground's height, and smooths that while Shift is held. */
  height?: boolean;
  /** Whether the brush's strength is how far it moves the ground. */
  strength?: boolean;
  /** Whether it can give the ground a tile besides. */
  tile?: boolean;
};

export const groundTools: Record<GroundTool, Facts> = {
  paint: {},
  raise: { opposite: "lower", height: true, strength: true, tile: true },
  lower: { opposite: "raise", height: true, strength: true, tile: true },
  plateau: { height: true, tile: true },
  smooth: { opposite: "roughen", height: true, tile: true },
  roughen: { opposite: "smooth", height: true, tile: true },
  noise: { height: true, strength: true, tile: true },
  blight: { opposite: "blightRemove" },
  blightRemove: { opposite: "blight" },
  boundary: { opposite: "boundaryRemove" },
  boundaryRemove: { opposite: "boundary" },
  cliffUpTwo: { opposite: "cliffDownTwo", tile: true },
  cliffUp: { opposite: "cliffDown", tile: true },
  cliffDown: { opposite: "cliffUp", tile: true },
  cliffDownTwo: { opposite: "cliffUpTwo", tile: true },
  cliffLevel: { tile: true },
  ramp: { tile: true },
  shallowWater: { tile: true },
  deepWater: { tile: true },
};

/** What a tool does with keys held: with Shift those for the height smooth, and with Ctrl one does the opposite. */
export function toolWith(
  tool: GroundTool,
  { ctrlKey, shiftKey }: { ctrlKey: boolean; shiftKey: boolean },
): GroundTool {
  const { height, opposite = tool } = groundTools[tool];
  if (shiftKey && height) return "smooth";
  return ctrlKey ? opposite : tool;
}

/**
 * What a brush covers at a point of the map: size − 1 corners each way from the nearest one, and half a tile more. World Editor's
 * round brush is the squares around its corners, those at most size − 1 from the nearest one. A ramp goes on the tile there,
 * whatever the brush.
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
  if (shape === "circle") {
    return circle(at(middle, level), (reach + 0.5) * tileSize, Math.max(32, size * 8));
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
