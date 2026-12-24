<script lang="ts">
/** A card as a node of the grid's Svelte Flow, with its name large while the grid is too small to read. */
import type { Node, NodeProps } from "@xyflow/svelte";
import type { CardView } from "../bridge/index.ts";
import Card from "./Card.svelte";
import { cardGrid } from "./cards.ts";
import { cardWidth, farZoom } from "./layout.ts";

let { data }: NodeProps<Node<{ card: CardView }>> = $props();

const grid = cardGrid();
const { card } = $derived(data);
const renaming = $derived(grid.editor.here.renaming?.id === card.id);

// A box that is typed in scrolls its own text. The wheel zooms everywhere else.
function onwheel(event: WheelEvent): void {
  const box = (event.target as HTMLElement).closest("textarea, .cm-editor");
  if (box?.contains(document.activeElement)) event.stopPropagation();
}
</script>

<div style:width="{cardWidth}px" {onwheel}>
  <Card {card} editor={grid.editor} drag={grid.drag} onfold={(folded) => grid.fold(card.id, folded)} />
  {#if grid.zoom < farZoom && !renaming}
    <div
      class="pointer-events-none absolute inset-x-0 top-0 line-clamp-2 rounded-[8px] bg-black/75 px-[0.3em] py-[0.15em] leading-[1.15] font-medium break-words text-white"
      style:font-size="{Math.min(14 / grid.zoom, 56)}px"
    >
      {card.name}
    </div>
  {/if}
</div>
