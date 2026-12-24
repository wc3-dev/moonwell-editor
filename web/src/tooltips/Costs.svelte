<script lang="ts">
/** What an object costs, with the game's icons, as its tooltips show it (mdlsvensson, 2026-10-27). */
import { Picture } from "../lists/index.ts";
import type { Cost } from "./tooltip.ts";

let { costs }: { costs: Cost[] } = $props();
</script>

{#if costs.length > 0}
  <div class="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-[12px]">
    {#each costs as { name, icon, amount } (name)}
      <span class="inline-flex items-center gap-1" title={name}>
        {#if icon}
          <Picture path={icon} class="size-4" />
          <span class="sr-only">{name}</span>
        {:else}
          <span class="text-[#a0a0a0]">{name}</span>
        {/if}
        {amount}
      </span>
    {/each}
  </div>
{/if}
