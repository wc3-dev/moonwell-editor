<script lang="ts">
/** The values of a light over the day, one under the other, and the hour that the map shows at. */
import { t } from "../../controls/index.ts";
import { clock } from "../light/values.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import LightRow from "./LightRow.svelte";

let { editor }: { editor: TerrainEditor } = $props();

const { light, sight } = $derived(editor);
const hours = [0, 3, 6, 9, 12, 15, 18, 21, 24];

/** The hour under the mouse on a line, to the nearest part of an hour. */
function hourAt({ clientX }: MouseEvent, line: HTMLElement, parts: number): number {
  const { left, width } = line.getBoundingClientRect();
  const hour = Math.min(Math.max((clientX - left) / Math.max(width, 1), 0), 1) * 24;
  return Math.round(hour * parts) / parts;
}

/** Has the hour follow the mouse, from where it is pressed on a line. */
function look(event: PointerEvent): void {
  const line = event.currentTarget as HTMLElement;
  if (event.type === "pointerdown") {
    if (event.button !== 0) return;
    line.setPointerCapture(event.pointerId);
  } else if (!line.hasPointerCapture(event.pointerId)) return;
  editor.showHour(hourAt(event, line, 12));
}

function onkeydown(event: KeyboardEvent): void {
  const steps = { ArrowLeft: -1, ArrowDown: -1, ArrowRight: 1, ArrowUp: 1 }[event.key];
  if (steps === undefined || event.altKey || event.ctrlKey) return;
  event.preventDefault();
  const step = event.shiftKey ? 1 : 0.25;
  editor.showHour(Math.min(Math.max(sight.hour + steps * step, 0), 24));
}
</script>

<!-- In a small window the shelf scrolls, as the hours need room to be told apart. -->
<div class="relative flex min-h-full min-w-[400px] flex-col pr-3">
  <div class="flex h-4 shrink-0">
    <span class="w-[148px] shrink-0"></span>
    <div
      class="relative flex-1 cursor-ew-resize text-small text-faint"
      role="slider"
      tabindex="0"
      aria-label={t("terrain.hour")}
      aria-valuemin={0}
      aria-valuemax={24}
      aria-valuenow={sight.hour}
      aria-valuetext={clock(sight.hour)}
      onpointerdown={look}
      onpointermove={look}
      {onkeydown}
    >
      {#each hours as hour (hour)}
        <span class="absolute -translate-x-1/2" style:left="{(hour / 24) * 100}%">{hour}</span>
      {/each}
    </div>
  </div>
  {#each light.values as timeline (timeline.quality)}
    <LightRow
      {editor}
      {timeline}
      {look}
      onadd={(event, line) => light.add(timeline.quality, hourAt(event, line, 4))}
    />
  {/each}
  {#if light.values.length > 0}
    <div class="pointer-events-none absolute inset-y-0 right-3 left-[148px]">
      <div
        class="absolute inset-y-0 w-px bg-accent"
        style:left="{(sight.hour / 24) * 100}%"
        data-hour
      ></div>
    </div>
  {/if}
</div>
