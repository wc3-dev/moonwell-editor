<script lang="ts">
/** A number to type, kept to its limits. What is no number is marked, and not sent. */
import { NumberBox } from "../../controls/index.ts";
import { boxLook } from "./box.ts";

type Props = {
  label: string;
  /** Null for none, such as when the things chosen differ in it. */
  value: number | null;
  /** Takes another. When it gives a promise, the box waits for that before it shows the value again. */
  onset: (value: number) => unknown;
  least?: number;
  most?: number;
  step?: number;
  whole?: boolean;
  disabled?: boolean;
  /** What stands in the empty box. */
  placeholder?: string;
  /** The number that an empty box is for; without it the box cannot be emptied. */
  empty?: number;
};

let {
  label,
  value,
  onset,
  least = Number.NEGATIVE_INFINITY,
  most = Number.POSITIVE_INFINITY,
  step,
  whole = false,
  disabled = false,
  placeholder,
  empty,
}: Props = $props();

let wrong = $state(false);
const now = $derived(value === null || value === empty ? Number.NaN : value);

async function set(typed: string): Promise<boolean> {
  const text = typed.trim().replace(",", ".");
  if (text === "") {
    if (empty !== undefined) await onset(empty);
    return true;
  }
  const number = whole ? Math.round(Number(text)) : Number(text);
  wrong = !Number.isFinite(number);
  if (wrong) return false;
  await onset(Math.min(Math.max(number, least), most));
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
  wide
  class="font-mono text-mono {boxLook(wrong)}"
/>
