/** What there is to choose between in what the map shows, in the order World Editor's View menu has it. */
import type { ThingKind } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import type { GridSize, Layers, PathingView } from "../mapView/index.ts";

/** The parts of the map that are shown or not. */
export type Switch = {
  [Key in keyof Layers]: Layers[Key] extends boolean ? Key : never;
}[keyof Layers];

export const grids: { of: GridSize; name: string }[] = [
  { of: "none", name: t("terrain.none") },
  { of: "large", name: t("terrain.grid.large") },
  { of: "medium", name: t("terrain.grid.medium") },
  { of: "small", name: t("terrain.grid.small") },
];

export const pathings: { of: PathingView; name: string }[] = [
  { of: "none", name: t("terrain.none") },
  { of: "ground", name: t("terrain.pathing.ground") },
  { of: "naval", name: t("terrain.pathing.naval") },
];

/** The layers with the grid's next size, in turn. */
export function nextGrid(layers: Layers): Layers {
  return { ...layers, grid: after(grids, layers.grid) };
}

/** The layers with the pathing's next view, in turn. */
export function nextPathing(layers: Layers): Layers {
  return { ...layers, pathing: after(pathings, layers.pathing) };
}

/** The layers with the ground's next look, in turn: as it is, as lines, and none. */
export function nextTerrain(layers: Layers): Layers {
  const { terrain, wireframe } = layers;
  if (!terrain) return { ...layers, terrain: true, wireframe: false };
  return wireframe
    ? { ...layers, terrain: false, wireframe: false }
    : { ...layers, wireframe: true };
}

/** The layers with the pathing of ships on, or none. */
export function navalSwitched(layers: Layers): Layers {
  return { ...layers, pathing: layers.pathing === "naval" ? "none" : "naval" };
}

/** The layers with one switched on or off. */
export function switched(layers: Layers, layer: Switch): Layers {
  return { ...layers, [layer]: !layers[layer] };
}

/** The layers with some kinds of placed things switched together: off while any of them shows, else on. */
export function kindsSwitched(layers: Layers, ...some: ThingKind[]): Layers {
  const others = new Set([...layers.kinds].filter((kind) => !some.includes(kind)));
  const showed = others.size < layers.kinds.size;
  return { ...layers, kinds: showed ? others : new Set([...others, ...some]) };
}

function after<Choice>(all: readonly { of: Choice }[], now: Choice): Choice {
  const at = all.findIndex((each) => each.of === now);
  return all[(at + 1) % all.length]?.of ?? now;
}
