<script lang="ts">
/** A section of the side panel, which opens and closes and stays so from object to object. */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import type { Snippet } from "svelte";

type Props = {
  title: string;
  open: boolean;
  /** How many there are in it; null while that is not known. */
  count?: number | null;
  /** What stands at the end of its heading. */
  action?: Snippet;
  children: Snippet;
};

let { title, open = $bindable(), count, action, children }: Props = $props();
</script>

<section aria-label={title} class="mb-1">
  <div class="-mx-1.5 mb-1 flex h-5 bg-raised">
    <h2 class="m-0 min-w-0 flex-1 text-[length:inherit]">
      <button
        type="button"
        class="flex size-full items-center gap-1 px-1.5 text-left font-semibold text-normal"
        aria-expanded={open}
        onclick={() => (open = !open)}
      >
        <span class="flex w-3 shrink-0 text-faint">
          {#if open}<ChevronDown size={12} />{:else}<ChevronRight size={12} />{/if}
        </span>
        {title}
        {#if count != null}
          <!-- At the right end, as the tree has its counts (mdlsvensson, 2026-10-29). -->
          <span class="ml-auto font-mono text-mono font-normal text-faint">{count}</span>
        {/if}
      </button>
    </h2>
    {@render action?.()}
  </div>
  {#if open}{@render children()}{/if}
</section>
