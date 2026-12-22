<script lang="ts">
/**
 * The minimap in the map view's corner: the whole map from above, with the part the view shows outlined. A click or a
 * drag on it moves the view there. It is drawn again a moment after the map changed.
 */
import type { MapRect } from "../bridge.gen.ts";
import { t } from "../text.ts";
import { fromPicture, onPicture } from "./minimap.ts";

type Props = {
  /** The map's edges. */
  map: MapRect;
  /** Goes up when the map changed. */
  changes: number;
  /** The corners of the ground the view shows. */
  seen: readonly [number, number][];
  /** Draws the whole map from above; null when it can't now. */
  draw: (size: number) => ImageData | null;
  onlook: (x: number, y: number) => void;
};

let { map, changes, seen, draw, onlook }: Props = $props();

const size = 168;
let canvas: HTMLCanvasElement | undefined = $state();
const scale = window.devicePixelRatio || 1;

$effect(() => {
  void changes;
  const target = canvas;
  if (!target) return;
  const timer = window.setTimeout(() => {
    const picture = draw(target.width);
    if (picture) target.getContext("2d")?.putImageData(picture, 0, 0);
  }, 300);
  return () => window.clearTimeout(timer);
});

const outline = $derived(seen.map(([x, y]) => onPicture(map, size, x, y).join(",")).join(" "));

function look(event: PointerEvent): void {
  if (!(event.buttons & 1) || !canvas) return;
  const box = canvas.getBoundingClientRect();
  onlook(...fromPicture(map, size, event.clientX - box.left, event.clientY - box.top));
}
</script>

<div
  class="absolute bottom-3 right-3 overflow-hidden rounded-ui border border-line bg-black"
  style="width: {size + 2}px; height: {size + 2}px"
  data-testid="minimap"
>
  <canvas
    bind:this={canvas}
    class="block cursor-crosshair"
    width={Math.round(size * scale)}
    height={Math.round(size * scale)}
    style="width: {size}px; height: {size}px"
    aria-label={t("mapView.minimap")}
    onpointerdown={(event) => {
      canvas?.setPointerCapture(event.pointerId);
      look(event);
    }}
    onpointermove={look}
  ></canvas>
  <svg class="pointer-events-none absolute inset-0" width={size} height={size} aria-hidden="true">
    {#if outline}
      <polygon points={outline} fill="none" stroke="white" stroke-width="1" />
    {/if}
  </svg>
</div>
