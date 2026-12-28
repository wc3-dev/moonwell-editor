<script lang="ts">
/** A section of values under a heading, which opens and closes. */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import type { Snippet } from "svelte";
import type { Folding } from "./folding.svelte.ts";

type Props = {
  title: string;
  /** Which sections are open, so that it stays as the user left it from one thing to the next. */
  folding: Folding;
  /** What it is among them; its title without this. */
  key?: string;
  /** What stands at the right end of its heading, such as how many there are in it. */
  note?: string | Snippet;
  /** What stands after that and does something else than to open it. */
  action?: Snippet;
  /** Whether the map changes something in it, which is told while it is closed. */
  changed?: boolean;
  /** Whether what is in it has room around it, and is not rows from edge to edge. */
  padded?: boolean;
  children: Snippet;
};

let {
  title,
  folding,
  key = title,
  note = "",
  action,
  changed = false,
  padded = false,
  children,
}: Props = $props();

const open = $derived(folding.isOpen(key));
</script>

<section aria-label={title}>
  <div class="flex h-5 bg-raised">
    <h2 class="m-0 min-w-0 flex-1 text-[length:inherit]">
      <button
        type="button"
        class="flex size-full items-center gap-1 px-1.5 text-left font-semibold text-normal"
        aria-expanded={open}
        data-changed={(changed && !open) || undefined}
        onclick={() => folding.set(key, !open)}
      >
        {#if open}<ChevronDown size={12} class="shrink-0" />{:else}<ChevronRight size={12} class="shrink-0" />{/if}
        <span class="truncate">{title}</span>
        {#if note}
          <!-- At the right end, as the tree has its counts (mdlsvensson, 2026-10-29). -->
          <span class="ml-auto shrink-0 font-normal text-faint">
            {#if typeof note === "string"}{note}{:else}{@render note()}{/if}
          </span>
        {/if}
      </button>
    </h2>
    {@render action?.()}
  </div>
  {#if open}
    {#if padded}
      <div class="px-2 pt-1.5 pb-2">{@render children()}</div>
    {:else}
      {@render children()}
    {/if}
  {/if}
</section>
