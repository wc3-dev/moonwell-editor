<script lang="ts">
/** A number to type, kept to its limits. What is no number is marked, and not sent. */

import { boxLook } from "./box.ts";
import NumberBox from "./NumberBox.svelte";

type Props = {
  label: string;
  /** Null for none, such as when the things chosen differ in it. */
  value: number | null;
  /** Takes another. When it gives a promise, the box waits for that before it shows the value again. */
  onset: (value: number) => unknown;
  /** The least there can be; for a whole number at the lowest what 32 bits hold, as the core has no more for one. */
  least?: number;
  /** The most there can be, in the same way. */
  most?: number;
  step?: number;
  whole?: boolean;
  disabled?: boolean;
  /** What stands in the empty box. */
  placeholder?: string;
  /** The number that an empty box is for; without it the box cannot be emptied. */
  empty?: number;
  /** How it looks, by whether what was typed is refused. */
  look?: (wrong: boolean) => string;
  /** Whether it is as wide as its number, and does not fill its place. */
  snug?: boolean;
};

let {
  label,
  value,
  onset,
  least,
  most,
  step,
  whole = false,
  disabled = false,
  placeholder,
  empty,
  look = (wrong) => `font-mono text-mono ${boxLook(wrong)}`,
  snug = false,
}: Props = $props();

const limits = $derived({
  least: least ?? (whole ? -(2 ** 31) : Number.NEGATIVE_INFINITY),
  most: most ?? (whole ? 2 ** 31 - 1 : Number.POSITIVE_INFINITY),
});
let wrong = $state(false);
const now = $derived(value === null || value === empty ? Number.NaN : value);

async function set(typed: string): Promise<boolean> {
  const text = typed.trim();
  if (text === "") {
    wrong = false;
    if (empty !== undefined) await onset(empty);
    return true;
  }
  const number = whole ? Math.round(Number(text)) : Number(text);
  wrong = !Number.isFinite(number);
  if (wrong) return false;
  await onset(Math.min(Math.max(number, limits.least), limits.most));
  return true;
}
</script>

<NumberBox
  {label}
  shown={Number.isNaN(now) ? "" : `${Math.round(now * 1000) / 1000}`}
  {now}
  {step}
  {whole}
  {disabled}
  {placeholder}
  {wrong}
  {set}
  dropped={() => (wrong = false)}
  wide={!snug}
  class={look(wrong)}
/>
