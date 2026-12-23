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

/** The layers with one switched on or off. */
export function switched(layers: Layers, layer: Switch): Layers {
  return { ...layers, [layer]: !layers[layer] };
}

/** The layers with a kind of placed thing switched on or off. */
export function kindSwitched(layers: Layers, kind: ThingKind): Layers {
  const kinds = new Set(layers.kinds);
  if (!kinds.delete(kind)) kinds.add(kind);
  return { ...layers, kinds };
}

function after<Choice>(all: readonly { of: Choice }[], now: Choice): Choice {
  const at = all.findIndex((each) => each.of === now);
  return all[(at + 1) % all.length]?.of ?? now;
}
