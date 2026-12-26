<script lang="ts">
/** Why the core refused a change, under the value it was for. */
import type { ThingValue } from "../../bridge/index.ts";
import type { ChosenValues } from "./chosenValues.svelte.ts";

let { values, of }: { values: ChosenValues; of: readonly ThingValue[] } = $props();

const why = $derived(values.refusal(...of));
</script>

{#if why}<p class="col-span-full m-0 text-warning" role="alert">{why}</p>{/if}
