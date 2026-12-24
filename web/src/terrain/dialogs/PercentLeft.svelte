<script lang="ts">
/** What some chances leave for nothing, or how much they are too many. */
import { t } from "../../controls/index.ts";
import { percentLeft } from "./chances.ts";

let { chances }: { chances: readonly { percent: number }[] } = $props();

const left = $derived(percentLeft(chances));
</script>

<span class="ml-auto text-small {left < 0 ? 'text-warning' : 'text-faint'}">
  {left < 0 ? t("terrain.chanceOver", { over: -left }) : t("terrain.chanceLeft", { left })}
</span>
