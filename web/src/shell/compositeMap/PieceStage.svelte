<script lang="ts">
/**
 * The maps that are pieced together, from above, as they will lie. Each is dragged where it goes and its edges keep to those of the
 * others; the edges of the chosen one are dragged to show less of it, but not those of the open map. The dashed line is what will be
 * played on.
 */
import type { CornerArea } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import type { Composite } from "./composite.svelte.ts";
import {
  areaOf,
  around,
  cropped,
  type Grip,
  highOf,
  isOpen,
  moved,
  type Piece,
  wholeOf,
  wideOf,
} from "./pieces.ts";

let { composite, disabled = false }: { composite: Composite; disabled?: boolean } = $props();

/** How near edges are drawn to each other, in pixels. */
const reach = 9;
/** The part of the stage that the maps take at most: there is room to drag one beside the others. */
const filled = 0.74;
/** The most pixels that a tile has. */
const closest = 3;
/** How many tiles an arrow key moves a piece with Shift. */
const stride = 8;

let width = $state(0);
let height = $state(0);

type View = { scale: number; x: number; y: number };
/** All maps in the middle. */
const fitting = $derived.by((): View => {
  const all = around(composite.pieces) ?? { left: 0, bottom: 0, right: 1, top: 1 };
  const scale = Math.min(
    ((width || 800) * filled) / wideOf(all),
    ((height || 500) * filled) / highOf(all),
    closest,
  );
  return { scale, x: (all.left + all.right) / 2, y: (all.bottom + all.top) / 2 };
});

/** A piece that is dragged: how it was, by which edge if not whole, where the pointer was and how the stage lay, which stays so. */
type Drag = { from: Piece; grip: Grip | null; x: number; y: number; view: View };
let drag = $state.raw<Drag | null>(null);
const view = $derived(drag?.view ?? fitting);

const pixelX = (x: number) => Math.round((width || 800) / 2 + (x - view.x) * view.scale);
const pixelY = (y: number) => Math.round((height || 500) / 2 - (y - view.y) * view.scale);
function place({ left, bottom, right, top }: CornerArea): string {
  const [x, y] = [pixelX(left), pixelY(top)];
  return `left: ${x}px; top: ${y}px; width: ${pixelX(right) - x}px; height: ${pixelY(bottom) - y}px`;
}

/** Where a map's whole picture is in the box of an area, so that the area shows what is there. */
function picture(piece: Piece, area: CornerArea): string {
  const whole = wholeOf(piece);
  const x = pixelX((whole.left + whole.right) / 2) - pixelX(area.left);
  const y = pixelY((whole.bottom + whole.top) / 2) - pixelY(area.top);
  const mirror = piece.mirrored ? " scaleX(-1)" : "";
  return (
    `left: ${x}px; top: ${y}px; width: ${piece.map.width * view.scale}px; ` +
    `height: ${piece.map.height * view.scale}px; ` +
    `transform: translate(-50%, -50%) rotate(${piece.turns * -90}deg)${mirror}`
  );
}

function onpointerdown(
  event: PointerEvent & { currentTarget: HTMLElement },
  piece: Piece,
  grip: Grip | null,
): void {
  if (event.button !== 0 || disabled) return;
  event.stopPropagation();
  event.currentTarget.setPointerCapture?.(event.pointerId);
  composite.chosenId = piece.id;
  drag = { from: piece, grip, x: event.clientX, y: event.clientY, view };
}

function onpointermove(event: PointerEvent): void {
  if (!drag) return;
  const { from, grip, x, y, view } = drag;
  const by = { x: (event.clientX - x) / view.scale, y: (y - event.clientY) / view.scale };
  const others = composite.pieces.filter(({ id }) => id !== from.id);
  const near = reach / view.scale;
  composite.set(grip ? cropped(from, grip, by, others, near) : moved(from, by, others, near));
}

const stop = () => {
  drag = null;
};

const ways: Record<string, [number, number]> = {
  ArrowLeft: [-1, 0],
  ArrowRight: [1, 0],
  ArrowUp: [0, 1],
  ArrowDown: [0, -1],
};
let stage: HTMLElement;
function onkeydown(event: KeyboardEvent, piece: Piece): void {
  if (disabled || drag || event.ctrlKey || event.altKey) return;
  const way = ways[event.key];
  if (way) {
    const by = event.shiftKey ? stride : 1;
    composite.set(moved(piece, { x: way[0] * by, y: way[1] * by }));
  } else if (event.key === "Delete") {
    composite.chosenId = piece.id;
    composite.remove();
    stage.focus();
  } else return;
  event.preventDefault();
}

/** The edges first: the corners lie over their ends. */
const grips: (Grip & { look: string })[] = [
  { x: 0, y: 1, look: "inset-x-0 -top-1.5 h-3 cursor-ns-resize" },
  { x: 0, y: -1, look: "inset-x-0 -bottom-1.5 h-3 cursor-ns-resize" },
  { x: -1, y: 0, look: "inset-y-0 -left-1.5 w-3 cursor-ew-resize" },
  { x: 1, y: 0, look: "inset-y-0 -right-1.5 w-3 cursor-ew-resize" },
  { x: -1, y: 1, look: "-top-2 -left-2 size-4 cursor-nwse-resize" },
  { x: 1, y: -1, look: "-right-2 -bottom-2 size-4 cursor-nwse-resize" },
  { x: 1, y: 1, look: "-top-2 -right-2 size-4 cursor-nesw-resize" },
  { x: -1, y: -1, look: "-bottom-2 -left-2 size-4 cursor-nesw-resize" },
];

const played = $derived(around(composite.pieces));
const chosen = $derived(composite.chosen);
/** The piece whose edge is dragged, all of whose map shows meanwhile. */
const cropping = $derived(drag?.grip ? chosen : null);
</script>

<!-- A press beside the maps lets go of the chosen one, which its row in the list takes back. -->
<div
  bind:this={stage}
  class="relative size-full min-h-0 touch-none overflow-hidden rounded-ui border border-line bg-deep outline-none select-none"
  bind:clientWidth={width}
  bind:clientHeight={height}
  role="group"
  tabindex="-1"
  aria-label={t("compositeMap.stage")}
  onpointerdown={() => (composite.chosenId = null)}
>
  {#if cropping}
    {@const whole = wholeOf(cropping)}
    <div class="absolute overflow-hidden opacity-30" style={place(whole)}>
      <img class="absolute max-w-none" src="data:image/png;base64,{cropping.map.picture}" alt="" style={picture(cropping, whole)} />
    </div>
  {/if}
  {#each composite.pieces as piece (piece.id)}
    {@const area = areaOf(piece)}
    <button
      type="button"
      class="absolute touch-none overflow-hidden bg-black outline-none {drag && piece.id === chosen?.id ? 'cursor-grabbing' : 'cursor-grab'}"
      style={place(area)}
      title={piece.map.title || piece.map.name}
      aria-label={piece.map.title || piece.map.name}
      aria-pressed={piece.id === chosen?.id}
      {disabled}
      data-piece={piece.id}
      onpointerdown={(event) => onpointerdown(event, piece, null)}
      {onpointermove}
      onpointerup={stop}
      onpointercancel={stop}
      onfocus={() => (composite.chosenId = piece.id)}
      onkeydown={(event) => onkeydown(event, piece)}
    >
      <img
        class="pointer-events-none absolute max-w-none"
        src="data:image/png;base64,{piece.map.picture}"
        alt=""
        draggable="false"
        style={picture(piece, area)}
      />
    </button>
  {/each}
  {#if played}
    <div class="pointer-events-none absolute border border-dashed border-white/60" style={place(played)}></div>
  {/if}
  {#if chosen}
    <div class="pointer-events-none absolute outline-2 outline-accent" style={place(areaOf(chosen))}>
      {#each disabled || isOpen(chosen) ? [] : grips as { x, y, look } (`${x} ${y}`)}
        <div
          class="pointer-events-auto absolute flex items-center justify-center {look}"
          role="none"
          data-grip="{x} {y}"
          onpointerdown={(event) => onpointerdown(event, chosen, { x, y })}
          {onpointermove}
          onpointerup={stop}
          onpointercancel={stop}
        >
          <span class="size-[7px] border border-black/60 bg-white"></span>
        </div>
      {/each}
    </div>
  {/if}
</div>
