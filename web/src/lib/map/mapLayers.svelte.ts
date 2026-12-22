/**
 * What the map view shows (World Editor's View menu): the kinds of placed thing, the regions, cameras, terrain and
 * water, how they are drawn, the grid, the pathing and the minimap. Kept while the app runs, whatever map is open.
 */
import { allLayers, type GridSize, type Layers, type PathingView } from "./gl/renderer.ts";

class MapLayers {
  /** Replaced whole with each change. */
  now = $state.raw<Layers>(allLayers);
  minimap = $state(true);
}

export const mapLayers = new MapLayers();

export const grids: GridSize[] = ["none", "large", "medium", "small"];
export const pathings: PathingView[] = ["none", "ground", "naval"];

/** The grid's next size, in turn. */
export function nextGrid(): void {
  const { grid } = mapLayers.now;
  const next = grids[(grids.indexOf(grid) + 1) % grids.length] ?? "none";
  mapLayers.now = { ...mapLayers.now, grid: next };
}

/** The pathing's next view, in turn. */
export function nextPathing(): void {
  const { pathing } = mapLayers.now;
  const next = pathings[(pathings.indexOf(pathing) + 1) % pathings.length] ?? "none";
  mapLayers.now = { ...mapLayers.now, pathing: next };
}
