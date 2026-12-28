<script lang="ts">
/** The arrow before a row of a tree that closes and opens it, or the room of one before a row that holds nothing. */
import { icons } from "./icons.ts";

/** `open` is null for a row that holds nothing. */
let { open, onclick }: { open: boolean | null; onclick: () => void } = $props();
</script>

{#if open === null}
  <span class="w-[13px] shrink-0"></span>
{:else}
  <button
    type="button"
    class="shrink-0 text-faint hover:text-normal"
    tabindex="-1"
    aria-hidden="true"
    onclick={(event) => {
      event.stopPropagation();
      onclick();
    }}
    ondblclick={(event) => event.stopPropagation()}
  >
    {#if open}<icons.chevronDown size={13} />{:else}<icons.chevronRight size={13} />{/if}
  </button>
{/if}
