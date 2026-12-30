<script lang="ts">
/** Where a lamp stands in the sky, seen from above: straight up in the middle, the horizon at the edge, north on top. */
import { t } from "../../controls/index.ts";
import type { LightTool, PointDrag } from "../light/light.svelte.ts";

let { light, place }: { light: LightTool; place: readonly number[] } = $props();

const [east = 0, north = 0] = $derived(place);
/** One under the horizon stands at the edge. */
const out = $derived(Math.max(Math.hypot(east, north), 1));

let drag: PointDrag | null = null;

function follow(event: PointerEvent): void {
  const disc = event.currentTarget as HTMLElement;
  if (event.type === "pointerdown") {
    if (event.button !== 0) return;
    disc.setPointerCapture(event.pointerId);
    drag = light.drag();
  }
  if (!drag) return;
  const { left, top, width, height } = disc.getBoundingClientRect();
  const to = [
    ((event.clientX - left) / width) * 2 - 1,
    1 - ((event.clientY - top) / height) * 2,
  ] as const;
  const far = Math.max(Math.hypot(...to), 1);
  drag.move({ value: to.map((part) => part / far) });
}

function end(): void {
  void drag?.end();
  drag = null;
}

// It can go while it is dragged on.
$effect(() => end);

const sides = [
  { name: t("terrain.light.north"), at: "top-0 left-1/2 -translate-x-1/2" },
  { name: t("terrain.light.east"), at: "right-1 top-1/2 -translate-y-1/2" },
  { name: t("terrain.light.south"), at: "bottom-0 left-1/2 -translate-x-1/2" },
  { name: t("terrain.light.west"), at: "left-1 top-1/2 -translate-y-1/2" },
];
</script>

<!-- The rows above have the same two numbers for the keyboard. -->
<div
  class="relative mx-auto mt-2 size-[150px] cursor-crosshair touch-none rounded-full border border-line bg-field"
  role="img"
  aria-label={t("terrain.light.sky")}
  onpointerdown={follow}
  onpointermove={follow}
  onpointerup={end}
  onpointercancel={end}
  onlostpointercapture={end}
>
  <div class="pointer-events-none absolute inset-1/4 rounded-full border border-line-faint"></div>
  {#each sides as { name, at } (name)}
    <span class="pointer-events-none absolute text-small text-faint {at}">{name}</span>
  {/each}
  <div
    class="pointer-events-none absolute size-3 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-accent bg-raised"
    style:left="{(1 + east / out) * 50}%"
    style:top="{(1 - north / out) * 50}%"
  ></div>
</div>
