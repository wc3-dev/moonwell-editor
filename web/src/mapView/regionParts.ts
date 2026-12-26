/** The parts a region is drawn with and taken hold of by. */
import { pathingRules } from "../bridge/index.ts";

/**
 * How far in from an edge the border goes, half a cell (mdlsvensson, 2026-12-26), and the mark at a corner, a cell; both go no
 * further than a share of the region, so that there is something left between them in a small one.
 */
export const regionParts = {
  border: pathingRules.cellSize / 2,
  corner: pathingRules.cellSize,
  share: 1 / 3,
};
