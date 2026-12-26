<script lang="ts">
/** A row with a whole number to drag. */

import type { Snippet } from "svelte";
import { Row } from "../../controls/index.ts";

type Props = {
  label: string;
  value: number;
  least: number;
  most: number;
  step?: number;
  disabled?: boolean;
  /** What stands after it in the row. */
  children?: Snippet;
};

let {
  label,
  value = $bindable(),
  least,
  most,
  step = 1,
  disabled = false,
  children,
}: Props = $props();
</script>

<Row {label}>
  <span class="flex items-center gap-1.5 {disabled ? 'opacity-45' : ''}">
    <input
      type="range"
      class="min-w-0 flex-1"
      aria-label={label}
      min={least}
      max={most}
      {step}
      {disabled}
      bind:value
    />
    <span class="min-w-6 text-right font-mono text-mono text-normal">{value}</span>
    {@render children?.()}
  </span>
</Row>
