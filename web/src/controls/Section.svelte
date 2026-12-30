<script lang="ts">
/** A part of a panel, with its heading. */
import type { Snippet } from "svelte";

type Props = {
  title: string;
  /** What stands at the end of its heading. */
  note?: string;
  /** Whether its heading shows, or is only for screen readers. */
  heading?: boolean;
  children: Snippet;
  class?: string;
};

let { title, note = "", heading = true, children, class: more = "" }: Props = $props();
</script>

<section aria-label={title} class={more}>
  {#if heading}
    <h2 class="m-0 mb-1.5 flex justify-between gap-2 text-small font-normal tracking-wider text-faint uppercase">
      <!-- The user may have named it, so it can be long. -->
      <span class="min-w-24 shrink-99 truncate" {title}>{title}</span><span class="truncate">{note}</span>
    </h2>
  {/if}
  {@render children()}
</section>
