import { readColor } from "../controls/index.ts";
import { type ListChange, remembered, rememberInList } from "../settings/index.ts";

/** How many colours of their own the user can keep. */
export const mostColors = 8;

const colorOf = (kept: unknown) => (typeof kept === "string" ? readColor(kept) : null);

const kept = (): unknown[] => {
  const all = remembered("tooltipColours");
  return Array.isArray(all) ? all : [];
};

/** The colours the user keeps for tooltips, `#rrggbb`. `state.json` has them, and anything else in it is left out. */
export function ownColors(): string[] {
  const colors = kept().map(colorOf);
  return colors.filter((color) => color !== null).slice(0, mostColors);
}

/** Keeps a colour, in the place of another or as the last one, or takes one away. */
export function changeColors({ remove, add }: ListChange): void {
  // As the file has it, which can be in capitals.
  const old = remove && kept().find((each) => colorOf(each) === remove);
  rememberInList(["tooltipColours"], { remove: typeof old === "string" ? old : undefined, add });
}
