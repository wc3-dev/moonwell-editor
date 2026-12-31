<script lang="ts">
/** Rows of a long list, which are made once they are near what shows of it. Until then there is room for them. */
import type { Snippet } from "svelte";

type Props = {
  /** What scrolls; undefined until it is there. */
  list: HTMLElement | undefined;
  /** How many rows there are. */
  count: number;
  /** Whether they are there from the start. */
  now: boolean;
  children: Snippet;
};

let { list, count, now, children }: Props = $props();

/** How high a row is with a value of one line, in pixels. */
const rowHeight = 24;
/** How far from what shows they are made: the keys go from one to the next. */
const margin = 800;

// Without a layout, as in the tests, all of them are near.
let near = $state(!("IntersectionObserver" in window));
let room: HTMLDivElement | undefined = $state();

$effect(() => {
  if (!room || !list) return;
  const observer = new IntersectionObserver(
    (entries) => {
      if (entries.some(({ isIntersecting }) => isIntersecting)) near = true;
    },
    { root: list, rootMargin: `${margin}px 0px` },
  );
  observer.observe(room);
  return () => observer.disconnect();
});
</script>

{#if now || near}
  {@render children()}
{:else}
  <div style:height="{count * rowHeight}px" bind:this={room}></div>
{/if}
