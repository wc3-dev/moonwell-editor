<script lang="ts">
/**
 * The minimap in the view's corner: the whole map from above, with the part the view shows outlined. A click or a drag on
 * it moves the view there.
 */
import { t } from "../controls/index.ts";
import { fromPicture, onPicture } from "../mapView/index.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

let { editor, room }: { editor: TerrainEditor; room: { width: number; height: number } } = $props();

// It leaves most of a small view free. A view with no size yet has the usual one.
const size = $derived(
  Math.round(Math.min(168, (room.width || 1000) * 0.32, (room.height || 1000) * 0.5)),
);
const sharp = () => Math.round(size * (window.devicePixelRatio || 1));
let pixels = $state(sharp());
let canvas: HTMLCanvasElement;

/** Keeps it as sharp as the screen: on one of another scale it has another size in the screen's pixels alone. */
function follow(canvas: HTMLCanvasElement): () => void {
  const sized = new ResizeObserver(() => {
    pixels = sharp();
  });
  sized.observe(canvas, { box: "device-pixel-content-box" });
  return () => sized.disconnect();
}

// Drawn a moment after the last change: while a map loads, one follows another. One with nothing to draw has none on it.
$effect(() => {
  void editor.pictures;
  void editor.drawn.scene;
  const wide = pixels;
  let late = false;
  const timer = setTimeout(async () => {
    const picture = await editor.view.picture(wide);
    if (late) return;
    const context = canvas.getContext("2d");
    if (picture) context?.putImageData(picture, 0, 0);
    else context?.clearRect(0, 0, wide, wide);
  }, 300);
  return () => {
    late = true;
    clearTimeout(timer);
  };
});

// The view's edges are read again with each move: another map has others.
const outline = $derived.by(() => {
  const { seen } = editor;
  const { edges } = editor.view;
  return edges ? seen.map(([x, y]) => onPicture(edges, size, x, y).join()).join(" ") : "";
});

function look(event: PointerEvent): void {
  const { edges } = editor.view;
  if (!(event.buttons & 1) || !edges) return;
  const box = canvas.getBoundingClientRect();
  const [x, y] = fromPicture(edges, size, event.clientX - box.left, event.clientY - box.top);
  editor.view.moveOver(x, y);
}
</script>

<div
  class="absolute bottom-3 right-3 overflow-hidden rounded-ui border border-line bg-black"
  style:width="{size + 2}px"
  style:height="{size + 2}px"
>
  <canvas
    bind:this={canvas}
    {@attach follow}
    class="block h-full w-full cursor-crosshair"
    width={pixels}
    height={pixels}
    aria-label={t("terrain.minimap")}
    onpointerdown={(event) => {
      canvas.setPointerCapture(event.pointerId);
      look(event);
    }}
    onpointermove={(event) => {
      // Not for a drag that began elsewhere.
      if (canvas.hasPointerCapture(event.pointerId)) look(event);
    }}
  ></canvas>
  <svg class="pointer-events-none absolute inset-0" width={size} height={size} aria-hidden="true">
    <polygon points={outline} fill="none" stroke="white" stroke-width="1" />
  </svg>
</div>
