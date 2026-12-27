<script lang="ts">
/**
 * A category as a grid in the way of Blueprints (mdlsvensson, 2026-10-31): a card for everything in it, which pans, zooms and
 * fits. A card that was never moved stands in a column. Moving one keeps the places of all, so nothing else jumps. Svelte
 * Flow pans, zooms and drags; the grid says where each card stands and where the view goes. Each category has a grid of its
 * own, which comes back as it was left.
 */
import "@xyflow/svelte/dist/base.css";
import {
  Background,
  BackgroundVariant,
  type Node,
  SvelteFlow,
  useSvelteFlow,
} from "@xyflow/svelte";
import { onDestroy, tick, untrack } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import type { CardView } from "../bridge/index.ts";
import { RightPress, t } from "../controls/index.ts";
import CardNode from "./CardNode.svelte";
import { setCardGrid } from "./cards.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import {
  type Box,
  columnsFor,
  columnsToKeep,
  farZoom,
  fitted,
  focused,
  grid,
  type KeptColumns,
  laidOut,
  maxZoom,
  minZoom,
  openZoom,
  placesToSave,
  titleInView,
  type View,
} from "./layout.ts";
import { gridMenu } from "./menus.ts";

type Props = { editor: TriggerEditor; category: number; cards: CardView[] };

let { editor, category, cards }: Props = $props();

const nodeTypes = { card: CardNode };
const flow = useSvelteFlow();
const { drag } = untrack(() => editor);

// How it was left, in the map that is open.
const { views } = untrack(() => editor.here);
const id = untrack(() => category);
const left = views.get(id);

let element: HTMLElement | undefined = $state();
let width = $state(0);
let height = $state(0);
// Svelte Flow keeps the view: it is read here, and moved only through `look`.
let view = $state.raw<View>(left?.view ?? { x: grid, y: grid, zoom: 1 });
let nodes = $state.raw<Node<{ card: CardView }>[]>([]);
const heights = new SvelteMap<number, number>();
// The columns are counted at first and when a card comes or goes, and each card stays in its own, so a card that grows does not
// reshape the grid.
let columns = $state(left?.columns ?? 1);
let kept = $state.raw<KeptColumns>(left?.kept ?? new Map());
let counted = left ? untrack(() => cards.length) : null;

const sizes = $derived(
  cards.map(({ id, place }) => ({ id, place, height: heights.get(id) ?? 120 })),
);
const boxes = $derived(laidOut(sizes, columns, kept));
const ready = $derived(width > 0 && cards.every(({ id }) => heights.has(id)));

// One that went before its cards were measured never had a view.
onDestroy(() => {
  if (counted !== null) views.set(id, { view, columns, kept });
});

setCardGrid({
  get editor() {
    return editor;
  },
  get zoom() {
    return view.zoom;
  },
  fold: (id, folded) => void editor.places.fold(id, folded, placesToSave(boxes)),
});

function look(next: View, glide = true): void {
  void flow.setViewport(next, { duration: glide ? 200 : 0 });
}

/** Brings a card to the top middle, large enough to read. */
function lookAt(box: Box): void {
  look(focused(box, width, Math.max(view.zoom, 0.85)));
}

// A card stands where its box is. What Svelte Flow has on a node, such as its measured size, stays.
$effect(() => {
  const before = new Map(untrack(() => nodes).map((node) => [node.id, node]));
  nodes = cards.map((card, at) => {
    const { x, y } = boxes[at] as Box;
    const id = String(card.id);
    const zIndex = editor.item?.id === card.id ? 5 : 0;
    const node = before.get(id);
    const { x: oldX, y: oldY } = node?.position ?? {};
    if (node?.data.card === card && node.zIndex === zIndex && oldX === x && oldY === y) return node;
    const position = { x, y };
    return {
      ...node,
      id,
      type: "card",
      position,
      data: { card },
      dragHandle: "[data-grip]",
      zIndex,
    };
  });
});

$effect(() => {
  for (const { id, measured } of nodes) {
    if (measured?.height !== undefined) heights.set(Number(id), measured.height);
  }
});

$effect(() => {
  if (!ready) return;
  const count = cards.length;
  const isNew = cards.some(({ id, place }) => !place && !kept.has(id));
  if (count === counted && !isNew) return;
  untrack(() => {
    const now = () =>
      columnsFor(
        cards.map(({ id }) => heights.get(id) ?? 0),
        width / height,
      );
    if (counted === null) {
      columns = now();
      look(fitted(boxes, width, height, openZoom), false);
    } else if (count !== counted) {
      // A category filled from empty is not to stay one long column.
      const more = now();
      if (more > columns) {
        columns = more;
        kept = new Map();
      }
    }
    counted = count;
    kept = columnsToKeep(sizes, boxes, kept);
  });
});

$effect(() => {
  const { here } = editor;
  const box = ready && boxes.find(({ id }) => id === here.flyTo);
  if (!box) return;
  untrack(() => lookAt(box));
  here.flyTo = null;
});

/** The room that the panel under a line that is written takes, in pixels. */
const panelHeight = 400;

// What was put on a card shows there, which can be a long way down it, and so does the line that is written.
$effect(() => {
  const { reveals } = editor.here;
  if (reveals === null || !ready) return;
  editor.here.reveals = null;
  void tick().then(() => {
    const isLine = reveals === "writing";
    const name = isLine ? "[data-write-line]" : `[data-function="${reveals}"]`;
    const card = element?.querySelector(name)?.getBoundingClientRect();
    const all = element?.getBoundingClientRect();
    if (!card || !all) return;
    const by = grid * 2;
    const over = all.top + by - card.top;
    const under = card.bottom + (isLine ? panelHeight : by) - all.bottom;
    const [left, right] = [all.left + by - card.left, card.right + by - all.right];
    const y = over > 0 ? over : under > 0 ? -Math.min(under, -over) : 0;
    const x = left > 0 ? left : right > 0 ? -Math.min(right, -left) : 0;
    if (x !== 0 || y !== 0) look({ ...view, x: view.x + x, y: view.y + y });
  });
});

// A name is typed where it can be read.
$effect(() => {
  const { renaming } = editor.here;
  if (renaming?.zone !== "grid") return;
  untrack(() => {
    const box = boxes.find(({ id }) => id === renaming.id);
    if (!box) return;
    if (view.zoom < farZoom || !titleInView(box, view, width, height)) lookAt(box);
  });
});

// Svelte Flow pans with the right button, but then has no menu of its own.
const right = new RightPress();

function oncontextmenu(event: MouseEvent): void {
  event.preventDefault();
  if ((event.target as HTMLElement).closest(".svelte-flow__node")) return;
  editor.letGo();
  editor.here.menu = { items: gridMenu(editor), at: { x: event.clientX, y: event.clientY } };
}
</script>

<div
  bind:this={element}
  bind:clientWidth={width}
  bind:clientHeight={height}
  class="card-grid relative h-full min-h-0 overflow-hidden bg-raised font-cards [--line-major:color-mix(in_srgb,var(--background-base)_70%,transparent)] [--line-minor:color-mix(in_srgb,var(--border-normal)_55%,transparent)]"
  role="presentation"
  onpointerdowncapture={right.onpointerdown}
  onmousedowncapture={(event) => event.button === 1 && event.preventDefault()}
  oncontextmenucapture={right.oncontextmenu}
  {oncontextmenu}
  ondragover={(event) => drag.overGrid(event)}
  ondrop={drag.drop}
  ondragend={drag.end}
>
  <SvelteFlow
    aria-label={t("triggers.grid")}
    bind:nodes
    bind:viewport={view}
    {nodeTypes}
    {minZoom}
    {maxZoom}
    snapGrid={[grid, grid]}
    nodeDragThreshold={4}
    paneClickDistance={4}
    panOnDrag={[0, 1, 2]}
    zoomOnDoubleClick={false}
    nodesDraggable={!editor.readOnly}
    nodesConnectable={false}
    nodesFocusable={false}
    edgesFocusable={false}
    elementsSelectable={false}
    autoPanOnNodeDrag={false}
    disableKeyboardA11y
    deleteKey={[]}
    selectionKey={[]}
    multiSelectionKey={[]}
    panActivationKey={[]}
    zoomActivationKey={[]}
    proOptions={{ hideAttribution: true }}
    onnodedragstop={({ targetNode }) => {
      if (!targetNode) return;
      const moved = { id: Number(targetNode.id), ...targetNode.position };
      const { x, y } = boxes.find(({ id }) => id === moved.id) ?? {};
      // A slip on the title bar goes back to where the card was.
      if (moved.x !== x || moved.y !== y) void editor.places.move(placesToSave(boxes, moved));
    }}
    onpaneclick={editor.letGo}
  >
    {#if grid * view.zoom >= 8}
      <Background id="minor" variant={BackgroundVariant.Lines} gap={grid} patternColor="var(--line-minor)" />
    {/if}
    <Background id="major" variant={BackgroundVariant.Lines} gap={grid * 5} patternColor="var(--line-major)" />
  </SvelteFlow>

  {#if cards.length === 0}
    <p class="pointer-events-none absolute inset-0 m-0 grid place-items-center text-muted">
      {t("triggers.emptyCategory")}
    </p>
  {/if}

  <div
    class="absolute top-2 right-2 z-5 flex items-center gap-2 rounded-md border border-black bg-panel px-2 py-0.5 text-muted"
  >
    <span title={t("triggers.zoom")}>{Math.round(view.zoom * 100)}%</span>
    <button
      type="button"
      class="text-normal hover:text-accent-text"
      onclick={() => look(fitted(boxes, width, height))}
    >
      {t("triggers.fit")}
    </button>
  </div>
</div>

<style>
/* Svelte Flow's hands give way to the arrow. A card's title bar has its hand itself. */
.card-grid :global(:is(.svelte-flow__pane, .svelte-flow__node).draggable) {
  cursor: default;
}
</style>
