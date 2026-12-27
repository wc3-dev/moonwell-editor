<script lang="ts">
/** True or False as a word alone, which a click turns (mdlsvensson, 2026-10-29). The second of a double click does nothing. */
import type { FieldView } from "../bridge/index.ts";
import { type FieldValues, turned } from "./values.ts";

type Props = {
  field: FieldView;
  look: string;
  values: FieldValues;
  set: (value: string) => Promise<boolean>;
};

let { field, look, values, set }: Props = $props();
</script>

<button
  type="button"
  class="inline-grid px-1.5 py-px text-left outline-none focus-visible:border-solid focus-visible:border-accent {look}"
  aria-label={field.label}
  aria-pressed={field.value === "1"}
  data-field="{field.id}:{field.level}"
  onclick={({ detail }) => detail < 2 && set(turned(field))}
>
  <!-- Both words are in it, so it is as wide for either. -->
  {#each ["1", "0"] as value (value)}
    <span class="invisible col-start-1 row-start-1" aria-hidden="true">{values.textFor(field, value)}</span>
  {/each}
  <span class="col-start-1 row-start-1">{values.textOf(field)}</span>
</button>
