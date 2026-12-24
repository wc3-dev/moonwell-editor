type Box = {
  /** Whether what is in it is refused, or World Editor warns of it. */
  wrong: boolean;
  /** Whether the map changes the field. */
  changed: boolean;
  selected: boolean;
};

/**
 * How the box of a value looks: its value alone, with a dashed edge under the mouse, the look of a box to type in while it
 * has the cursor (mdlsvensson, 2026-10-28) or its field is selected (mdlsvensson, 2026-10-29), and the changed colour.
 */
export function boxLook({ wrong, changed, selected }: Box): string {
  const box = wrong
    ? "border-warning bg-warning-background"
    : selected
      ? "border-transparent bg-field"
      : "border-transparent bg-transparent hover:border-dashed hover:border-muted";
  return `rounded-ui border font-mono text-mono ${box} ${changed ? "text-changed" : "text-normal"}`;
}

/** What is typed in, besides `boxLook`. */
export const typeLook =
  "py-px outline-none placeholder:text-faint focus:border-solid focus:border-accent focus:bg-field read-only:cursor-default";
