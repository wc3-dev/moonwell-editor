<script lang="ts">
/** Says that the things chosen have not all the list that shows, which a change of it gives to all of them. */
import type { ThingValue } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import type { ChosenValues } from "./chosenValues.svelte.ts";

let { values, of }: { values: ChosenValues; of: ThingValue } = $props();
</script>

{#if values.differs(of)}<p class="m-0 px-2 py-1 text-faint">{t("terrain.prop.differ")}</p>{/if}
