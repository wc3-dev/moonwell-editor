<script lang="ts" generics="Item">
/**
 * A list that can have thousands of rows, of which only those in view are drawn. Every row has the same height, so the row
 * at a scroll position is a division away. The keys go to the list and never to a row: a row scrolled out of view is taken
 * out of the page, and the focus with it.
 */
import type { Snippet } from "svelte";
import type { HTMLAttributes } from "svelte/elements";

type Props = {
  /** Its name for screen readers. */
  label: string;
  role: "tree" | "listbox";
  items: readonly Item[];
  keyOf: (item: Item) => string;
  /** How high a row is, in pixels. Each has to be exactly that. */
  rowHeight: number;
  row: Snippet<[Item]>;
  /** Told how far it is scrolled sideways, for headings over it. */
  onsideways?: (left: number) => void;
} & Pick<HTMLAttributes<HTMLDivElement>, "class" | "onkeydown" | "oncontextmenu">;

let {
  label,
  role,
  items,
  keyOf,
  rowHeight,
  row,
  onsideways,
  class: more = "min-h-0 flex-1",
  ...rest
}: Props = $props();

/** How many rows are drawn before and after those in view. */
const beyond = 12;

let scroller: HTMLDivElement | undefined = $state();
let scrollTop = $state(0);
let height = $state(0);

const first = $derived(Math.max(0, Math.floor(scrollTop / rowHeight) - beyond));
const last = $derived(Math.ceil((scrollTop + height) / rowHeight) + beyond);

export function focus(): void {
  scroller?.focus({ preventScroll: true });
}

/** Scrolls to a row, unless it is in view. */
export function show(at: number): void {
  if (at < 0 || !scroller) return;
  const top = at * rowHeight;
  if (top < scroller.scrollTop || top + rowHeight > scroller.scrollTop + scroller.clientHeight) {
    scroller.scrollTop = Math.max(0, top - scroller.clientHeight / 2);
  }
}

export function scrollSideways(left: number): void {
  if (scroller) scroller.scrollLeft = left;
}

function onscroll(): void {
  scrollTop = scroller?.scrollTop ?? 0;
  onsideways?.(scroller?.scrollLeft ?? 0);
}

/** Where a row's menu opens for the key that asks for one: under the start of it, once it is in view. */
export function menuPlaceOf(at: number): { x: number; y: number } {
  show(at);
  const { left = 0, top = 0 } = scroller?.getBoundingClientRect() ?? {};
  return { x: left + 28, y: top + (at + 1) * rowHeight - (scroller?.scrollTop ?? 0) };
}
</script>

<!-- Both roles are for what the arrow keys move through, so it takes the focus. -->
<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
<div
  class="overflow-auto outline-none {more}"
  {role}
  aria-label={label}
  tabindex="0"
  bind:this={scroller}
  bind:clientHeight={height}
  {onscroll}
  {...rest}
>
  <div class="relative" style:height="{items.length * rowHeight}px">
    <div class="absolute inset-x-0 top-0" style:transform="translateY({first * rowHeight}px)">
      {#each items.slice(first, last) as item (keyOf(item))}
        {@render row(item)}
      {/each}
    </div>
  </div>
</div>
