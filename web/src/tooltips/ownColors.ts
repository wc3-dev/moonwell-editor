import { readColor } from "../controls/index.ts";
import { remember, remembered } from "../settings/index.ts";

/** How many colours of their own the user can keep. */
export const mostColors = 8;

/** The colours the user keeps for tooltips, `#rrggbb`. `state.json` has them, and anything else in it is left out. */
export function ownColors(): string[] {
  const kept = remembered("tooltipColours");
  if (!Array.isArray(kept)) return [];
  const colors = kept.map((color) => (typeof color === "string" ? readColor(color) : null));
  return colors.filter((color) => color !== null).slice(0, mostColors);
}

export const keepColors = (colors: string[]): void => remember("tooltipColours", colors);
