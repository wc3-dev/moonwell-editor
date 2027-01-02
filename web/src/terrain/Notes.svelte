<script lang="ts">
/** What there is to say about the drawing, over the map, which has the mouse everywhere but on a button. */
import { TextButton } from "../controls/index.ts";
import type { Note } from "./terrain.svelte.ts";

let { notes }: { notes: readonly Note[] } = $props();
</script>

{#each notes as { text, warn, action } (text)}
  <div class="flex items-center gap-2 rounded-ui bg-panel/90 px-2 py-1 {warn ? 'text-warning' : 'text-muted'}">
    <p class="m-0">{text}</p>
    {#if action}
      <span class="pointer-events-auto shrink-0">
        <TextButton onclick={action.run}>{action.name}</TextButton>
      </span>
    {/if}
  </div>
{/each}
