<script lang="ts">
/** Rows of a name and a value beside it. */
import type { Snippet } from "svelte";

type Props = {
  children: Snippet;
  /** Whether the names have the room of a dialog. */
  wide?: boolean;
};

let { children, wide = false }: Props = $props();
</script>

<div
  class="grid items-center gap-x-2 gap-y-1 {wide
    ? 'grid-cols-[130px_minmax(0,1fr)]'
    : 'grid-cols-[84px_minmax(0,1fr)]'}"
>
  {@render children()}
</div>
