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

<!-- Svelte Flow leaves the left button to a card only while cards can be dragged, but a script is to be selected all the same. -->
<div class="nopan" style:width="{cardWidth}px" {onwheel}>
  <Card
    {card}
    editor={grid.editor}
    large={grid.zoom < farZoom && !renaming ? Math.min(14 / grid.zoom, 56) : null}
    onfold={(folded) => grid.fold(card.id, folded)}
  />
</div>
