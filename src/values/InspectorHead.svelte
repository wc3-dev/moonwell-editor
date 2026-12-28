<script lang="ts">
/** The top of an inspector: what is selected, and at the right end what is done with it. */
import type { Snippet } from "svelte";

type Props = {
  title: string;
  /** What the mouse over the title tells. */
  hint?: string | undefined;
  /** What stands small after it, such as its id. */
  note?: string;
  children?: Snippet;
};

let { title, hint, note = "", children }: Props = $props();
</script>

<div class="flex shrink-0 items-center gap-2 px-2 py-1">
  <span class="min-w-0 truncate font-semibold text-normal" title={hint}>{title}</span>
  {#if note}<span class="shrink-0 font-mono text-mono text-faint">{note}</span>{/if}
  {#if children}<span class="ml-auto flex shrink-0 items-center gap-1">{@render children()}</span>{/if}
</div>
