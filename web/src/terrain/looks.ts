/** The names and icons of the tools, as the toolbar and the shelf show them. */
import Activity from "@lucide/svelte/icons/activity";
import ArrowBigDownDash from "@lucide/svelte/icons/arrow-big-down-dash";
import ArrowBigUpDash from "@lucide/svelte/icons/arrow-big-up-dash";
import ArrowDownToLine from "@lucide/svelte/icons/arrow-down-to-line";
import ArrowUpToLine from "@lucide/svelte/icons/arrow-up-to-line";
import AudioWaveform from "@lucide/svelte/icons/audio-waveform";
import ChevronsDown from "@lucide/svelte/icons/chevrons-down";
import ChevronsUp from "@lucide/svelte/icons/chevrons-up";
import Circle from "@lucide/svelte/icons/circle";
import Droplet from "@lucide/svelte/icons/droplet";
import Droplets from "@lucide/svelte/icons/droplets";
import Equal from "@lucide/svelte/icons/equal";
import Flag from "@lucide/svelte/icons/flag";
import Leaf from "@lucide/svelte/icons/leaf";
import Minus from "@lucide/svelte/icons/minus";
import Mountain from "@lucide/svelte/icons/mountain";
import MousePointer2 from "@lucide/svelte/icons/mouse-pointer-2";
import Move from "@lucide/svelte/icons/move";
import Paintbrush from "@lucide/svelte/icons/paintbrush";
import Rotate3d from "@lucide/svelte/icons/rotate-3d";
import RotateCcw from "@lucide/svelte/icons/rotate-ccw";
import RotateCw from "@lucide/svelte/icons/rotate-cw";
import Scaling from "@lucide/svelte/icons/scaling";
import Scan from "@lucide/svelte/icons/scan";
import Shovel from "@lucide/svelte/icons/shovel";
import Skull from "@lucide/svelte/icons/skull";
import Spline from "@lucide/svelte/icons/spline";
import Square from "@lucide/svelte/icons/square";
import SquareDashed from "@lucide/svelte/icons/square-dashed";
import SquareX from "@lucide/svelte/icons/square-x";
import Sun from "@lucide/svelte/icons/sun";
import TreePine from "@lucide/svelte/icons/tree-pine";
import TrendingUp from "@lucide/svelte/icons/trending-up";
import TrianglesUpDown from "@lucide/svelte/icons/triangles-centerline-dashed-horizontal";
import TrianglesLeftRight from "@lucide/svelte/icons/triangles-centerline-dashed-vertical";
import Video from "@lucide/svelte/icons/video";
import WavesArrowDown from "@lucide/svelte/icons/waves-arrow-down";
import type {
  Arrangement,
  BrushShape,
  GroundTool,
  GroupPosition,
  Kind,
  ThingKind,
} from "../bridge/index.ts";
import { type Icon, type MapPick, t } from "../controls/index.ts";
import { kindLooks } from "../lists/index.ts";
import { type BrushGroup, groundTools, groupTools } from "./groundTools.ts";
import type { ToolGroup } from "./tools.svelte.ts";

export type Look = {
  name: string;
  icon: Icon;
  /** The class of its colour, where it has one of its own. */
  color?: string;
  /** Its tooltip, where that says more than its name. */
  hint?: string;
};

/** The groups of tools, in the order the toolbar has them. */
export const groupLooks: Record<ToolGroup, Look> = {
  select: { name: t("terrain.group.select"), icon: MousePointer2 },
  move: { name: t("terrain.group.move"), icon: Move },
  rotate: { name: t("terrain.group.rotate"), icon: Rotate3d },
  scale: { name: t("terrain.group.scale"), icon: Scaling },
  selectArea: { name: t("terrain.group.selectArea"), icon: Scan },
  ground: { name: t("terrain.group.ground"), icon: Shovel },
  cliffs: { name: t("terrain.group.cliffs"), icon: Mountain },
  water: { name: t("terrain.group.water"), icon: Droplets },
  place: { name: t("terrain.group.place"), icon: TreePine },
  regions: { name: t("terrain.group.regions"), icon: SquareDashed },
  cameras: { name: t("terrain.group.cameras"), icon: Video },
  light: { name: t("terrain.group.light"), icon: Sun },
};

/** The tools are icons with their names as tooltips (mdlsvensson, 2026-11-07), which say too what the keys turn them into. */
export const toolLooks: Record<GroundTool, Look> = {
  paint: { name: t("terrain.tool.paint"), icon: Paintbrush },
  raise: { name: t("terrain.tool.raise"), icon: ChevronsUp },
  lower: { name: t("terrain.tool.lower"), icon: ChevronsDown },
  plateau: { name: t("terrain.tool.plateau"), icon: Equal },
  smooth: { name: t("terrain.tool.smooth"), icon: Spline },
  roughen: { name: t("terrain.tool.roughen"), icon: Activity },
  noise: { name: t("terrain.tool.noise"), icon: AudioWaveform },
  blight: { name: t("terrain.tool.blight"), icon: Skull },
  blightRemove: { name: t("terrain.tool.blightRemove"), icon: Leaf },
  boundary: { name: t("terrain.tool.boundary"), icon: SquareX },
  boundaryRemove: { name: t("terrain.tool.boundaryRemove"), icon: SquareDashed },
  cliffUpTwo: { name: t("terrain.tool.cliffUpTwo"), icon: ArrowBigUpDash },
  cliffUp: { name: t("terrain.tool.cliffUp"), icon: ArrowUpToLine },
  cliffDown: { name: t("terrain.tool.cliffDown"), icon: ArrowDownToLine },
  cliffDownTwo: { name: t("terrain.tool.cliffDownTwo"), icon: ArrowBigDownDash },
  cliffLevel: { name: t("terrain.tool.cliffLevel"), icon: Minus },
  ramp: { name: t("terrain.tool.ramp"), icon: TrendingUp },
  shallowWater: { name: t("terrain.tool.shallowWater"), icon: Droplet },
  deepWater: { name: t("terrain.tool.deepWater"), icon: WavesArrowDown },
};

/**
 * The tools of a group with brushes as they are offered. The one in hand shows what it does now, which is the opposite of what it
 * is for when it is turned round.
 */
export const offeredTools = (
  group: BrushGroup,
  { offered, tool }: { offered: GroundTool | null; tool: GroundTool | null },
) =>
  groupTools[group].map((of) => {
    const does = of === offered ? (tool ?? of) : of;
    const { height, opposite } = groundTools[does];
    const look = toolLooks[does];
    const hints = [
      look.name,
      ...(opposite ? [t("terrain.tool.withCtrl", { tool: toolLooks[opposite].name })] : []),
      ...(height && does !== "smooth"
        ? [t("terrain.tool.withShift", { tool: toolLooks.smooth.name })]
        : []),
    ];
    return { of, ...look, hint: hints.join("\n") };
  });

export const shapeLooks: Record<BrushShape, Look> = {
  circle: { name: t("terrain.shape.circle"), icon: Circle },
  square: { name: t("terrain.shape.square"), icon: Square },
};

/** The ways to turn and mirror what is chosen or pasted, in the order they are offered. */
export const arrangementLooks: Record<Arrangement, Look> = {
  left: { name: t("terrain.turnLeft"), icon: RotateCcw },
  right: { name: t("terrain.turnRight"), icon: RotateCw },
  mirrorX: { name: t("terrain.mirrorX"), icon: TrianglesLeftRight },
  mirrorY: { name: t("terrain.mirrorY"), icon: TrianglesUpDown },
};

/** The kind of object that a kind of placed thing is; null for a start location, which is none. */
export const objectKindOf = (kind: ThingKind): Kind | null =>
  kind === "startLocation" ? null : kind;

/** The kinds of thing to place, as the object page has them. */
export const thingLooks: Record<ThingKind, Look> = {
  unit: kindLooks.unit,
  item: kindLooks.item,
  destructable: kindLooks.destructable,
  doodad: kindLooks.doodad,
  startLocation: { name: t("terrain.layer.startLocations"), icon: Flag, color: "text-normal" },
};

/** What a position of a random group holds. */
export const positionNames: Record<GroupPosition, string> = {
  unit: t("terrain.position.unit"),
  building: t("terrain.position.building"),
  item: t("terrain.position.item"),
};

/** What the user can point at for another page, in a sentence. */
export const pickNames: Record<MapPick, string> = {
  unit: t("terrain.pick.unit"),
  item: t("terrain.pick.item"),
  destructable: t("terrain.pick.destructable"),
  region: t("terrain.pick.region"),
  camera: t("terrain.pick.camera"),
  point: t("terrain.pick.point"),
};

/** Looks as the choices of a control. */
export function choicesOf<Value extends string>(looks: Record<Value, Look>, of?: readonly Value[]) {
  return (of ?? (Object.keys(looks) as Value[])).map((value) => ({ of: value, ...looks[value] }));
}
