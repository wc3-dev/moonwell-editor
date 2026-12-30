<script lang="ts">
/** A page's inspector: the values of what is selected, in rows and sections as an object's fields are. */
import type { Snippet } from "svelte";

type Props = {
  label: string;
  /** What stays at its top while the rest scrolls (`InspectorHead`). */
  head?: Snippet;
  children: Snippet;
};

let { label, head, children }: Props = $props();
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={label}>
  {@render head?.()}
  <!-- The scroll bar has its room always, or all that is as wide as the panel would shake as the bar comes and goes. -->
  <div
    class="flex min-h-0 flex-1 flex-col overflow-auto pb-1.5 [--least-value:0px] [--names:clamp(70px,36%,170px)] [scrollbar-gutter:stable]"
  >
    {@render children()}
  </div>
</aside>
