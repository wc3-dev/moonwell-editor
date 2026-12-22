/**
 * The Terrain Editor's tools: which group the header has on (none: the view selects and picks as before), its tool
 * (each group keeps the last one used), the brush's outline, size and strength, the tile a paint gives and the cliff
 * type a cliff tool gives, how new things stand, and what is chosen on the map. Kept for the session, as the object
 * editor keeps its kind.
 */

import type { MapAction } from "../app/keymap.ts";
import type {
  Arrangement,
  BrushShape,
  CornerArea,
  GroundTool,
  PasteParts,
  PlaceKind,
  PlaceType,
  ThingChange,
  ThingsChange,
  WholeChange,
} from "../bridge.gen.ts";
import type { Standing } from "./placing.ts";
import type { CameraMark, MapSceneView, PlacedThing, RegionMark } from "./scene.ts";

/** The header's groups of terrain tools. */
export type ToolGroup = "select" | "ground" | "cliffs" | "water" | "place" | "regions" | "cameras";

/** The groups whose tools are brushes on the ground. */
export type BrushGroup = "ground" | "cliffs" | "water";

/** World Editor's Advanced menu's dialogs, and the properties of the things chosen. */
export type TerrainDialog =
  | "bounds"
  | "tileset"
  | "replaceTiles"
  | "replaceThings"
  | "heights"
  | "itemTables"
  | "randomGroups"
  | "properties";

/** The region or camera chosen on the map. */
export type ChosenMark =
  | { kind: "region"; number: number; region: RegionMark }
  | { kind: "camera"; number: number; camera: CameraMark };

export const terrainTools = $state<{
  group: ToolGroup | null;
  tool: GroundTool;
  last: Record<BrushGroup, GroundTool>;
  shape: BrushShape;
  size: number;
  strength: number;
  tile: string | null;
  /** Whether the height, cliff and water tools give the corners the tile chosen too. */
  alsoTile: boolean;
  cliffType: number;
  /** Whether the cliff tools leave the water as it is. */
  keepWater: boolean;
  /** The Place group's choice: the kind and type of thing a click places, and the player a unit goes to. */
  place: { kind: PlaceKind; type: string | null; owner: number };
  /** How new things stand, and how many a click places: a brush's size, 1 for one. */
  standing: Standing;
  placeSize: number;
  /** What the Select group chooses: placed things, or a piece of the terrain. */
  selects: "things" | "area";
  area: CornerArea | null;
  /** Whether what was copied follows the mouse, to be pasted with the next click; and what of it a paste puts down. */
  pasting: boolean;
  parts: Required<PasteParts>;
  mark: ChosenMark | null;
  dialog: TerrainDialog | null;
}>({
  group: null,
  tool: "Paint",
  last: { ground: "Paint", cliffs: "CliffUp", water: "ShallowWater" },
  shape: "Circle",
  size: 3,
  strength: 16,
  tile: null,
  alsoTile: false,
  cliffType: 0,
  keepWater: false,
  place: { kind: "Unit", type: null, owner: 0 },
  standing: { facing: 270, randomFacing: false, scaling: "all", scale: 1, variation: null },
  placeSize: 1,
  selects: "things",
  area: null,
  pasting: false,
  parts: { tiles: true, heights: true, cliffs: true, water: true, things: true },
  mark: null,
  dialog: null,
});

class Chosen {
  /** Replaced whole with each choice, in the order chosen. */
  things = $state.raw<readonly PlacedThing[]>([]);
  /** What the Place group's click places, once the app has told; null for none. */
  type = $state.raw<PlaceType | null>(null);
}

/** The placed things chosen on the map in the Select or Place group, as the view draws them. */
export const chosen = new Chosen();

/** The changes the docks and dialogs ask of the map view, which draws them; null while no view shows. */
export type MapActions = {
  /** Carries out a command of the Terrain Editor's (a key, or the command palette). */
  run: (action: MapAction) => void;
  /** Sends a change to placed things and chooses those it names; gives why it was refused, or "". */
  things: (change: () => Promise<ThingsChange>) => Promise<string>;
  /** Sends a change to the whole terrain; gives what it changed, or why it was refused. */
  whole: (change: () => Promise<WholeChange>) => Promise<WholeChange | string>;
  /** Sends a change to a region or camera and chooses the one it names; gives why it was refused, or "". */
  mark: (kind: "region" | "camera", change: () => Promise<ThingChange>) => Promise<string>;
  choose: (numbers: number[]) => void;
  chooseMark: (kind: "region" | "camera", number: number) => void;
  /** The scene as the view draws it now; null before it is read. */
  scene: () => MapSceneView | null;
  /** Turns or mirrors what is being pasted, or else the things chosen, about their middle. */
  arrange: (how: Arrangement) => void;
  copy: () => void;
  cut: () => void;
  paste: () => void;
  remove: () => void;
  /** Looks at the things or the mark chosen. */
  frame: () => void;
  /** A new camera from the view, the chosen one aimed at the view, and the view moved to it. */
  newCamera: () => void;
  aimCamera: () => void;
  lookThrough: () => void;
  /** Draws the minimap's picture from the view and keeps it in the map; gives why it was refused, or "". */
  minimap: () => Promise<string>;
};
export const mapActions: { now: MapActions | null } = { now: null };

/** Whether `group` is one whose tools are brushes. */
export function isBrushGroup(group: ToolGroup | null): group is BrushGroup {
  return group === "ground" || group === "cliffs" || group === "water";
}

/** Whether placed things are chosen, moved and copied in `group`. */
export function choosesThings(group: ToolGroup | null): boolean {
  return group === "select" || group === "place";
}

/** Turns `group` on (a brush group with the tool it had last), or off when it is on. */
export function toggleGroup(group: ToolGroup): void {
  terrainTools.mark = null;
  terrainTools.pasting = false;
  const next = terrainTools.group === group ? null : group;
  if (!choosesThings(next)) chosen.things = [];
  terrainTools.group = next;
  if (isBrushGroup(next)) terrainTools.tool = terrainTools.last[next];
}

/**
 * Lets go of what was chosen in the map that was open: the placed things, a region or camera (each by its number), a
 * piece of the terrain and the type a click places (a custom id names another type, or none, in another map).
 */
export function forgetMapChoices(): void {
  chosen.things = [];
  terrainTools.mark = null;
  terrainTools.area = null;
  terrainTools.pasting = false;
  terrainTools.dialog = null;
  terrainTools.place.type = null;
}

/** Picks `tool` in the group that is on, which keeps it for next time. */
export function chooseTool(tool: GroundTool): void {
  terrainTools.tool = tool;
  if (isBrushGroup(terrainTools.group)) terrainTools.last[terrainTools.group] = tool;
}

/** What each tool does while Shift is held, as World Editor turns its brushes round; the others stay. */
const reversed: Partial<Record<GroundTool, GroundTool>> = {
  Raise: "Lower",
  Lower: "Raise",
  Smooth: "Roughen",
  Roughen: "Smooth",
  Blight: "BlightRemove",
  BlightRemove: "Blight",
  Boundary: "BoundaryRemove",
  BoundaryRemove: "Boundary",
  CliffUpTwo: "CliffDownTwo",
  CliffUp: "CliffDown",
  CliffDown: "CliffUp",
  CliffDownTwo: "CliffUpTwo",
};

/** The tool a stroke uses: the one chosen, or what it does turned round. */
export function strokeTool(tool: GroundTool, turned: boolean): GroundTool {
  return turned ? (reversed[tool] ?? tool) : tool;
}

/** Whether `tool` goes on while the button is held still. */
export function repeats(tool: GroundTool): boolean {
  return ["Raise", "Lower", "Smooth", "Roughen", "Noise"].includes(tool);
}

/** Whether how far `tool` moves the ground is the brush's strength. */
export function hasStrength(tool: GroundTool): boolean {
  return tool === "Raise" || tool === "Lower" || tool === "Noise";
}

/** Whether `tool` can give the corners a tile beside what it does. */
export function takesTile(tool: GroundTool): boolean {
  return !["Paint", "Blight", "BlightRemove", "Boundary", "BoundaryRemove"].includes(tool);
}

/** The largest brush, as the app allows (GroundTools.Largest). */
export const largestBrush = 8;

/**
 * The outline of a brush of `size` at `x`, `y` (2 × size − 1 corners across, as World Editor's), as a loop of points on
 * the map: round or square around the corner nearest, half a tile outside the corners it covers, as the app's
 * GroundTools.Covered counts them. A ramp (`tiles`) covers 2 × size − 1 tiles around the tile under it instead.
 */
export function brushOutline(
  left: number,
  bottom: number,
  x: number,
  y: number,
  shape: BrushShape,
  size: number,
  tiles = false,
): [number, number][] {
  const snap = (value: number) => (tiles ? Math.floor(value) + 0.5 : Math.round(value));
  const cx = left + snap((x - left) / 128) * 128;
  const cy = bottom + snap((y - bottom) / 128) * 128;
  const radius = ((2 * size - 1) / 2) * 128;
  if (shape === "Square") {
    return [
      [cx - radius, cy - radius],
      [cx + radius, cy - radius],
      [cx + radius, cy + radius],
      [cx - radius, cy + radius],
    ];
  }
  const steps = Math.max(16, size * 8);
  return Array.from({ length: steps }, (_, i) => {
    const angle = (i / steps) * Math.PI * 2;
    return [cx + Math.cos(angle) * radius, cy + Math.sin(angle) * radius] as [number, number];
  });
}
