<script lang="ts">
/** The two parts of the shelf: how the tool in hand is set, and what the next click makes. */
import type { Snippet } from "svelte";

let { settings, picks }: { settings: Snippet; picks?: Snippet } = $props();
</script>

<div
  class="flex min-h-0 flex-col gap-3 overflow-auto px-2.5 py-2 {picks
    ? 'w-[45%] min-w-[180px] max-w-[270px] shrink-0 border-r border-line-faint'
    : 'flex-1'}"
>
  {@render settings()}
</div>
{#if picks}
  <div class="flex min-h-0 min-w-0 flex-1 flex-col gap-3 overflow-auto px-2.5 py-2">
    {@render picks()}
  </div>
{/if}
