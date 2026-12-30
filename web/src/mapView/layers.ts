/** What the view shows of the map, as World Editor's View menu has it. */
import type { ThingKind } from "../bridge/index.ts";

/** The grid's lines: every 512, 128 or 32 units. */
export type GridSize = "none" | "large" | "medium" | "small";

/** Which pathing is painted on the ground. */
export type PathingView = "none" | "ground" | "naval";

export type Layers = {
  kinds: ReadonlySet<ThingKind>;
  regions: boolean;
  cameras: boolean;
  /** The ground and cliffs. */
  terrain: boolean;
  water: boolean;
  /** The sun's cast shadows (HD and Definitive Edition), the baked and unit shadow pictures (Classic). */
  shadows: boolean;
  /** Off: textures at full brightness, unlit. */
  lighting: boolean;
  /** Ground, cliffs and models as lines. */
  wireframe: boolean;
  fog: boolean;
  /** The camera bounds and playable area outlines. */
  bounds: boolean;
  grid: GridSize;
  /** The colour of its lines, 0xRRGGBB. */
  gridColor: number;
  pathing: PathingView;
};

/** The map as it is: every part shown, no grid, pathing, bounds, fog or wireframe. */
export const allLayers: Layers = {
  kinds: new Set<ThingKind>(["unit", "item", "startLocation", "destructable", "doodad"]),
  regions: true,
  cameras: true,
  terrain: true,
  water: true,
  shadows: true,
  lighting: true,
  wireframe: false,
  fog: false,
  bounds: false,
  grid: "none",
  gridColor: 0xffffff,
  pathing: "none",
};
