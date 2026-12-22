/** The classes the Terrain Editor's docks and dialogs share. */

/** A box to type in or pick from. */
export const boxClass =
  "min-w-0 w-full rounded-ui border border-transparent bg-field px-2 py-px text-normal outline-none focus:border-accent disabled:opacity-45";

/** A section's heading. */
export const headingClass =
  "mb-1.5 flex justify-between text-small uppercase tracking-wider text-faint";

/** A button with a text, in a dock. */
export const buttonClass =
  "rounded-ui border border-transparent bg-raised px-2 py-px text-soft hover:text-normal disabled:opacity-45 disabled:hover:text-soft";

/** A small button with an icon: pressed or not. */
export function iconClass(on: boolean): string {
  return `grid h-[26px] w-[30px] place-items-center rounded-ui border disabled:opacity-45 ${
    on
      ? "border-accent bg-accent-background text-accent-text"
      : "border-transparent bg-raised text-muted hover:text-normal"
  }`;
}
