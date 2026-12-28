<script lang="ts">
/** Why the core refused a change of values that are no row of their own. */
import type { ThingValue } from "../../bridge/index.ts";
import type { ChosenValues } from "./chosenValues.svelte.ts";

let { values, of }: { values: ChosenValues; of: readonly ThingValue[] } = $props();

const why = $derived(values.refusal(...of));
</script>

{#if why}<p class="m-0 px-2 py-1 text-warning" role="alert">{why}</p>{/if}
