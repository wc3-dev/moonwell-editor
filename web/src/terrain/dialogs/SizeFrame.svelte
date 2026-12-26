<script lang="ts">
/**
 * The map from above with its size as a frame round it, whose edges and corners are dragged as a region's are (mdlsvensson,
 * 2026-12-26). The map stays where it is: what is taken off it is dimmed, and what is added is empty.
 */
import type { SetBoundsArgs } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { dragged, type Grip } from "./bounds.ts";

type Props = {
  editor: TerrainEditor;
  map: { columns: number; rows: number };
  edit: SetBoundsArgs;
  /** What its width is to its height, while that stays; null while it may be any. */
  ratio: number | null;
  onset: (edit: SetBoundsArgs) => void;
};

let { editor, map, edit, ratio, onset }: Props = $props();

const height = 440;
let width = $state(0);
const across = $derived(map.columns - 1);
const up = $derived(map.rows - 1);

/** How many pixels a tile has while there is room to drag, which is about a fifth of the map to each side. */
const usual = $derived(0.66 * Math.min((width || 500) / across, height / up));
/** The same, less when the frame would reach out of sight. */
const scale = $derived.by(() => {
  const reach = (tiles: number, one: number, other: number) => tiles / 2 + Math.max(one, other, 0);
  return Math.min(
    usual,
    (0.47 * (width || 500)) / reach(across, edit.addLeft, edit.addRight),
    (0.47 * height) / reach(up, edit.addBottom, edit.addTop),
  );
});

/** A rectangle's place, from the tiles that it goes beyond each side of the map. */
function place(left: number, bottom: number, right: number, top: number): string {
  const x = Math.round((width || 500) / 2 - (across / 2 + left) * scale);
  const y = Math.round(height / 2 - (up / 2 + top) * scale);
  const wide = Math.round((across + left + right) * scale);
  const high = Math.round((up + bottom + top) * scale);
  return `left: ${x}px; top: ${y}px; width: ${wide}px; height: ${high}px`;
}
const whole = $derived(place(0, 0, 0, 0));
const frame = $derived(place(edit.addLeft, edit.addBottom, edit.addRight, edit.addTop));
const played = $derived(
  place(
    edit.addLeft - edit.left,
    edit.addBottom - edit.bottom,
    edit.addRight - edit.right,
    edit.addTop - edit.top,
  ),
);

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

/** Where a drag began, and what the map and the scale were then. */
let drag: { x: number; y: number; edit: SetBoundsArgs; scale: number } | null = null;

function onpointerdown(event: PointerEvent & { currentTarget: HTMLElement }): void {
  if (event.button !== 0) return;
  event.currentTarget.setPointerCapture?.(event.pointerId);
  drag = { x: event.clientX, y: event.clientY, edit, scale };
}

function onpointermove(event: PointerEvent, grip: Grip): void {
  if (!drag) return;
  const by = {
    x: (event.clientX - drag.x) / drag.scale,
    y: (drag.y - event.clientY) / drag.scale,
  };
  onset(dragged(map, drag.edit, grip, by, ratio));
}

const stop = () => (drag = null);

/** The picture is a square with the map in its middle. */
const side = $derived(Math.max(across, up));
const pixels = $derived(Math.max(1, Math.round(side * usual * (window.devicePixelRatio || 1))));
let canvas: HTMLCanvasElement;
$effect(() => {
  void editor.pictures;
  let late = false;
  void editor.view.picture(pixels).then((picture) => {
    if (picture && !late) canvas.getContext("2d")?.putImageData(picture, 0, 0);
  });
  return () => {
    late = true;
  };
});
</script>

<div
  class="relative w-full touch-none overflow-hidden rounded-ui border border-line bg-deep select-none"
  style:height="{height + 2}px"
  bind:clientWidth={width}
  role="group"
  aria-label={t("terrain.minimap")}
>
  <div class="absolute bg-accent/25" style={frame}></div>
  <div class="absolute flex items-center justify-center overflow-hidden bg-black" style={whole}>
    <canvas
      bind:this={canvas}
      class="shrink-0"
      width={pixels}
      height={pixels}
      style:width="{side * scale}px"
      style:height="{side * scale}px"
    ></canvas>
  </div>
  <div class="pointer-events-none absolute border border-dashed border-white/50" style={played}></div>
  <!-- Its shadow dims all that is not on the map any more. -->
  <div
    class="absolute shadow-[0_0_0_2000px_rgb(0_0_0/0.6)] outline outline-white"
    style={frame}
    data-frame
  >
    {#each grips as { x, y, look } (`${x} ${y}`)}
      <div
        class="absolute flex items-center justify-center {look}"
        role="none"
        data-grip="{x} {y}"
        {onpointerdown}
        onpointermove={(event) => onpointermove(event, { x, y })}
        onpointerup={stop}
        onpointercancel={stop}
      >
        <span class="size-[7px] border border-black/60 bg-white"></span>
      </div>
    {/each}
  </div>
</div>
