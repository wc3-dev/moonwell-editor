type Box = {
  /** Whether what is in it is refused, or World Editor warns of it. */
  wrong?: boolean;
  /** Whether the map changes the value. */
  changed?: boolean;
  /** Whether its row is selected. */
  selected?: boolean;
};

/**
 * How the box of a value looks: its value alone, with a dashed edge under the mouse, the look of a box to type in while it
 * has the cursor (mdlsvensson, 2026-10-28) or its row is selected (mdlsvensson, 2026-10-29), and the changed colour.
 */
export function valueLook({ wrong = false, changed = false, selected = false }: Box = {}): string {
  const box = wrong
    ? "border-warning bg-warning-background"
    : selected
      ? "border-transparent bg-field"
      : "border-transparent bg-transparent enabled:hover:border-dashed enabled:hover:border-muted";
  return `rounded-ui border font-mono text-mono disabled:opacity-45 ${box} ${changed ? "text-changed" : "text-normal"}`;
}

/** The same of a box to type in. */
export const typeLook = (box?: Box): string =>
  `${valueLook(box)} py-px outline-none placeholder:text-faint focus:border-solid focus:border-accent focus:bg-field read-only:cursor-default`;
