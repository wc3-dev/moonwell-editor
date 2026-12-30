/** How a box to type in looks. One whose text is refused is marked. */
export const boxLook = (wrong = false): string =>
  `rounded-ui border ${wrong ? "border-warning" : "border-transparent"} bg-field py-px text-normal outline-none placeholder:text-faint focus:border-accent disabled:opacity-45`;
