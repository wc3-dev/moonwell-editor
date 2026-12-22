<script lang="ts">
/** A label and a number to type, one row of a two-column grid; it sends the number once it is typed. */
import { boxClass } from "./dock.ts";

type Props = {
  label: string;
  /** null shows an empty box: the things chosen differ in it. */
  value: number | null;
  onset: (value: number) => void;
  min?: number;
  max?: number;
  step?: number | "any";
  disabled?: boolean;
  /** What an empty box stands for: "its type's". */
  placeholder?: string;
  /** What to send for a box left empty; without it, an empty box changes nothing. */
  empty?: number;
};

let {
  label,
  value,
  onset,
  min,
  max,
  step = "any",
  disabled = false,
  placeholder,
  empty,
}: Props = $props();

const shown = $derived(
  value === null || value === empty ? "" : String(Math.round(value * 1000) / 1000),
);

function send(input: HTMLInputElement): void {
  const text = input.value.trim();
  const typed = text === "" ? empty : Number(text);
  if (typed === undefined || Number.isNaN(typed) || typed === value) {
    input.value = shown;
    return;
  }
  const kept = Math.min(Math.max(typed, min ?? -Infinity), max ?? Infinity);
  // The value the page gives back may be the same as before, which would leave what was typed in the box.
  input.value = String(typed === empty ? "" : kept);
  onset(typed === empty ? typed : kept);
}
</script>

<label class="contents">
  <span class="truncate text-soft" title={label}>{label}</span>
  <input
    type="number"
    class="{boxClass} font-mono text-mono"
    {min}
    {max}
    {step}
    {disabled}
    {placeholder}
    value={shown}
    onchange={(event) => send(event.currentTarget)}
  />
</label>
