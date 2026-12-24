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
  /** Whether it goes on while the button is held still. */
  repeats?: boolean;
  /** Whether the brush's strength is how far it moves the ground. */
  strength?: boolean;
  /** Whether it can give the ground a tile besides. */
  tile?: boolean;
};

export const groundTools: Record<GroundTool, Facts> = {
  paint: {},
  raise: { withShift: "lower", repeats: true, strength: true, tile: true },
  lower: { withShift: "raise", repeats: true, strength: true, tile: true },
  plateau: { tile: true },
  smooth: { withShift: "roughen", repeats: true, tile: true },
  roughen: { withShift: "smooth", repeats: true, tile: true },
  noise: { repeats: true, strength: true, tile: true },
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
 * What a brush covers at a point of the map: 2 × size − 1 corners across around the nearest one, and half a tile more. A
 * ramp goes on tiles, so its brush is around the middle of one.
 */
export function brushOutline(
  { shape, size }: Pick<Brush, "shape" | "size">,
  tool: GroundTool,
  [x, y]: readonly [number, number],
  { left, bottom }: Pick<Scene, "left" | "bottom">,
): Outline {
  const { tileSize } = groundRules;
  const snap = (value: number) => (tool === "ramp" ? Math.floor(value) + 0.5 : Math.round(value));
  const middleX = left + snap((x - left) / tileSize) * tileSize;
  const middleY = bottom + snap((y - bottom) / tileSize) * tileSize;
  const radius = (size - 0.5) * tileSize;
  if (shape === "square") {
    return rectangle([middleX - radius, middleY - radius, middleX + radius, middleY + radius]);
  }
  return circle([middleX, middleY], radius, Math.max(16, size * 8));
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
