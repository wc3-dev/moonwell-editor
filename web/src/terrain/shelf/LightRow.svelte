<script lang="ts">
/**
 * One value of a light over the day: a colour as a strip, a strength or how high the lamp stands as a line, with the points it goes
 * between. A press on it shows the map at that hour, a double click makes a point, and a point can be dragged.
 */
import { type LightTimeline, lightRules } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import { leastDrag } from "../hands/hand.ts";
import type { PointDrag } from "../light/light.svelte.ts";
import { clock, hexOfColor, lineOf, qualities, standOf, valueAt } from "../light/values.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";

type Props = {
  editor: TerrainEditor;
  timeline: LightTimeline;
  /** Shows the map at the hour under the mouse. */
  look: (event: PointerEvent) => void;
  onadd: (event: MouseEvent, line: HTMLElement) => void;
};

let { editor, timeline, look, onadd }: Props = $props();

const { light, sight } = $derived(editor);
const own = $derived(light.view?.own ?? false);
const { name, sort } = $derived(qualities[timeline.quality]);
const line = $derived(lineOf(timeline));
const { points } = $derived(timeline);

/** What of a value the line shows. */
const levelOf = (value: readonly number[]): number =>
  sort === "direction" ? standOf(value).height : (value[0] ?? 0);

/** What a press on a point started: where, what the point had, and which ways it has moved since. */
type Press = {
  x: number;
  y: number;
  hour: number;
  level: number;
  most: number;
  across: boolean;
  up: boolean;
  drag: PointDrag | null;
};
let press = $state.raw<Press | null>(null);

/** The level at the top of the row, which stays while a point is dragged. */
const most = $derived.by(() => {
  if (press) return press.most;
  if (sort === "direction") return 90;
  return Math.max(1, ...line.map(({ value }) => levelOf(value))) * 1.1;
});
const down = (value: readonly number[]): number =>
  sort === "color" ? 50 : (1 - Math.min(Math.max(levelOf(value) / most, 0), 1)) * 100;

const strip = $derived(
  `linear-gradient(to right, ${line.map(({ hour, value }) => `${hexOfColor(value)} ${((hour / 24) * 100).toFixed(2)}%`).join(", ")})`,
);
const now = $derived(valueAt(timeline, sight.hour));
const nowText = $derived(
  sort === "color"
    ? hexOfColor(now)
    : sort === "direction"
      ? `${Math.round(levelOf(now))}°`
      : levelOf(now).toFixed(2),
);

function hold(event: PointerEvent, point: number): void {
  // The row under a point that cannot be changed shows its hour.
  if (!own || event.button !== 0) return;
  // The row has nothing to do with it.
  event.stopPropagation();
  light.choose({ quality: timeline.quality, point });
  const { chosen } = light;
  if (!chosen) return;
  (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
  const { clientX: x, clientY: y } = event;
  const level = levelOf(chosen.value);
  press = { x, y, hour: chosen.hour, level, most, across: false, up: false, drag: null };
}

function move(event: PointerEvent): void {
  if (!press) return;
  const [right, up] = [event.clientX - press.x, press.y - event.clientY];
  // A point at midnight stays there.
  const across = press.across || (press.hour > 0 && Math.abs(right) >= leastDrag);
  const lifts = press.up || (sort === "number" && Math.abs(up) >= leastDrag);
  if (!across && !lifts) return;
  const drag = press.drag ?? light.drag();
  press = { ...press, across, up: lifts, drag };
  const { width, height } = box?.getBoundingClientRect() ?? { width: 1, height: 1 };
  const hour = press.hour + (right / width) * 24;
  const level = press.level + (up / height) * press.most;
  drag?.move({
    ...(across && { hour: Math.round(hour * 4) / 4 }),
    ...(lifts && { value: [Math.min(Math.max(level, 0), lightRules.mostIntensity)] }),
  });
}

function end(): void {
  void press?.drag?.end();
  press = null;
}

// A row can go while a point of it is dragged.
$effect(() => end);

let box = $state<HTMLElement>();

function onkeydown(event: KeyboardEvent, point: number): void {
  const [hours, levels] =
    { ArrowLeft: [-0.25, 0], ArrowRight: [0.25, 0], ArrowUp: [0, 0.05], ArrowDown: [0, -0.05] }[
      event.key
    ] ?? [];
  if (hours === undefined || levels === undefined || event.altKey || event.ctrlKey) return;
  event.preventDefault();
  light.choose({ quality: timeline.quality, point });
  const { chosen } = light;
  if (!chosen) return;
  if (hours !== 0) void light.set({ hour: chosen.hour + hours });
  else if (sort === "number") {
    const level = levelOf(chosen.value) + levels;
    void light.set({ value: [Math.min(Math.max(level, 0), lightRules.mostIntensity)] });
  }
}
</script>

<div class="flex min-h-6 border-t border-line-faint {sort === 'number' ? 'flex-[2]' : 'flex-1'}">
  <span class="flex w-[148px] shrink-0 items-center gap-1.5 pr-3">
    <span class="flex-1 truncate text-soft" title={name}>{name}</span>
    {#if sort === "color"}
      <span class="h-3 w-6 rounded-ui border border-line" style:background={nowText} title={nowText}></span>
    {:else}
      <span class="font-mono text-mono text-muted">{nowText}</span>
    {/if}
  </span>
  <div
    class="relative min-w-0 flex-1 py-1 {own ? '' : 'opacity-60'}"
    role="group"
    aria-label={name}
  >
    <!-- The keyboard has the hour above and the points in it. -->
    <div
      class="relative h-full"
      role="presentation"
      bind:this={box}
      onpointerdown={look}
      onpointermove={look}
      ondblclick={(event) => own && box && onadd(event, box)}
    >
      {#if sort === "color"}
        <div class="pointer-events-none absolute inset-0 rounded-ui border border-line" style:background={strip}></div>
      {:else}
        <svg
          class="pointer-events-none absolute inset-0 h-full w-full overflow-visible text-muted"
          viewBox="0 0 24 100"
          preserveAspectRatio="none"
          aria-hidden="true"
        >
          <polyline
            points={line.map(({ hour, value }) => `${hour},${down(value)}`).join(" ")}
            fill="none"
            stroke="currentColor"
            stroke-width="1.5"
            vector-effect="non-scaling-stroke"
          />
        </svg>
      {/if}
      {#each points as { hour, value }, point (point)}
        {@const chosen =
          light.chosen?.mark.quality === timeline.quality && light.chosen.mark.point === point}
        <button
          type="button"
          class="absolute -translate-x-1/2 -translate-y-1/2 rounded-full border border-white shadow-[0_0_0_1px_rgb(0_0_0/0.6)] {chosen
            ? 'z-10 size-[13px] outline-2 outline-offset-1 outline-accent'
            : 'size-[11px]'}"
          style:left="{(hour / 24) * 100}%"
          style:top="{down(value)}%"
          style:background={sort === "color" ? hexOfColor(value) : "var(--background-raised)"}
          disabled={!own}
          title={clock(hour)}
          aria-label={t("terrain.light.pointAt", { value: name, hour: clock(hour) })}
          aria-pressed={chosen}
          onpointerdown={(event) => hold(event, point)}
          onpointermove={move}
          onpointerup={end}
          onpointercancel={end}
          onlostpointercapture={end}
          onclick={({ detail }) => {
            // The mouse's press has chosen it already, and may have dragged it since.
            if (detail === 0) light.choose({ quality: timeline.quality, point });
          }}
          ondblclick={(event) => event.stopPropagation()}
          onkeydown={(event) => onkeydown(event, point)}
        ></button>
      {/each}
    </div>
  </div>
</div>
