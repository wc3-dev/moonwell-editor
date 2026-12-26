<script lang="ts">
/** The triggers that a change would take a value away from, and what comes of it. Nothing when there are none. */
import { t, tCount } from "../controls/index.ts";

let { names }: { names: string[] } = $props();
</script>

{#if names.length > 0}
  <p class="m-0 mt-2">{tCount("triggers.emptied", names.length)}</p>
  <ul class="m-0 my-1 max-h-40 list-disc overflow-auto pl-5 text-normal">
    {#each names as name, index (index)}<li>{name}</li>{/each}
  </ul>
  <p class="m-0 text-warning">{t("triggers.emptiedScript")}</p>
{/if}
