/** The names and icons of the tools, as the toolbar and the shelf show them. */
import type { Arrangement, GroundTool, GroupPosition, Kind, ThingKind } from "../bridge/index.ts";
import { editorIcons, type Icon, icons, mapIcons, t } from "../controls/index.ts";
import { kindLooks } from "../lists/index.ts";
import { type BrushGroup, groundTools, groupTools, type OfferedShape } from "./groundTools.ts";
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
  select: { name: t("terrain.group.select"), icon: icons.pointer },
  move: { name: t("terrain.group.move"), icon: icons.move },
  rotate: { name: t("terrain.group.rotate"), icon: icons.rotate },
  scale: { name: t("terrain.group.scale"), icon: icons.scale },
  selectArea: { name: t("terrain.group.selectArea"), icon: mapIcons.area },
  ground: { name: t("terrain.group.ground"), icon: icons.shovel },
  cliffs: { name: t("terrain.group.cliffs"), icon: editorIcons.terrain },
  water: { name: t("terrain.group.water"), icon: icons.water },
  place: { name: t("terrain.group.place"), icon: kindLooks.unit.icon },
  regions: { name: t("terrain.group.regions"), icon: mapIcons.region },
  cameras: { name: t("terrain.group.cameras"), icon: mapIcons.camera },
  light: { name: t("terrain.group.light"), icon: editorIcons.light },
};

/** The tools are icons with their names as tooltips (mdlsvensson, 2026-11-07), which say too what the keys turn them into. */
export const toolLooks: Record<GroundTool, Look> = {
  paint: { name: t("terrain.tool.paint"), icon: icons.paint },
  raise: { name: t("terrain.tool.raise"), icon: icons.raise },
  lower: { name: t("terrain.tool.lower"), icon: icons.lower },
  plateau: { name: t("terrain.tool.plateau"), icon: icons.plateau },
  smooth: { name: t("terrain.tool.smooth"), icon: icons.smooth },
  roughen: { name: t("terrain.tool.roughen"), icon: icons.roughen },
  noise: { name: t("terrain.tool.noise"), icon: icons.noise },
  blight: { name: t("terrain.tool.blight"), icon: icons.skull },
  blightRemove: { name: t("terrain.tool.blightRemove"), icon: icons.leaf },
  boundary: { name: t("terrain.tool.boundary"), icon: icons.boundary },
  boundaryRemove: { name: t("terrain.tool.boundaryRemove"), icon: icons.boundaryRemove },
  cliffUpTwo: { name: t("terrain.tool.cliffUpTwo"), icon: icons.cliffUpTwo },
  cliffUp: { name: t("terrain.tool.cliffUp"), icon: icons.cliffUp },
  cliffDown: { name: t("terrain.tool.cliffDown"), icon: icons.cliffDown },
  cliffDownTwo: { name: t("terrain.tool.cliffDownTwo"), icon: icons.cliffDownTwo },
  cliffLevel: { name: t("terrain.tool.cliffLevel"), icon: icons.cliffLevel },
  ramp: { name: t("terrain.tool.ramp"), icon: icons.ramp },
  shallowWater: { name: t("terrain.tool.shallowWater"), icon: icons.droplet },
  deepWater: { name: t("terrain.tool.deepWater"), icon: icons.deepWater },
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

export const shapeLooks: Record<OfferedShape, Look> = {
  circle: { name: t("terrain.shape.circle"), icon: icons.circle },
  square: { name: t("terrain.shape.square"), icon: icons.square },
};

/** The ways to turn and mirror what is chosen or pasted, in the order they are offered. */
export const arrangementLooks: Record<Arrangement, Look> = {
  left: { name: t("terrain.turnLeft"), icon: icons.rotateLeft },
  right: { name: t("terrain.turnRight"), icon: icons.rotateRight },
  mirrorX: { name: t("terrain.mirrorX"), icon: icons.mirrorX },
  mirrorY: { name: t("terrain.mirrorY"), icon: icons.mirrorY },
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
  startLocation: {
    name: t("terrain.layer.startLocations"),
    icon: mapIcons.startLocation,
    color: "text-normal",
  },
};

/** What a position of a random group holds. */
export const positionNames: Record<GroupPosition, string> = {
  unit: t("terrain.position.unit"),
  building: t("terrain.position.building"),
  item: t("terrain.position.item"),
};

/** Looks as the choices of a control. */
export function choicesOf<Value extends string>(looks: Record<Value, Look>, of?: readonly Value[]) {
  return (of ?? (Object.keys(looks) as Value[])).map((value) => ({ of: value, ...looks[value] }));
}
