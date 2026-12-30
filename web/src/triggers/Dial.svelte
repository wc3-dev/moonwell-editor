<script lang="ts">
/** A direction to turn with the mouse: degrees from east, counter-clockwise, as the game has them. The arrow keys turn it too. */
import { t } from "../controls/index.ts";

type Props = {
  label: string;
  angle: number;
  onturn: (angle: number) => void;
};

let { label, angle, onturn }: Props = $props();

const middle = 38;
const reach = 28;
const radians = $derived((angle * Math.PI) / 180);
const [x, y] = $derived([middle + reach * Math.cos(radians), middle - reach * Math.sin(radians)]);

/** The compass points, which a click takes at once. */
const points = [
  [0, t("triggers.value.east")],
  [90, t("triggers.value.north")],
  [180, t("triggers.value.west")],
  [270, t("triggers.value.south")],
] as const;

function turn(event: PointerEvent & { currentTarget: SVGSVGElement }): void {
  const { left, top, width } = event.currentTarget.getBoundingClientRect();
  const [right, up] = [event.clientX - left - width / 2, top + width / 2 - event.clientY];
  const degrees = (Math.atan2(up, right) * 180) / Math.PI;
  // To five degrees, and to one with Shift.
  const step = event.shiftKey ? 1 : 5;
  onturn((Math.round(degrees / step) * step + 360) % 360);
}

function onkeydown(event: KeyboardEvent): void {
  const by = { ArrowLeft: 5, ArrowUp: 5, ArrowRight: -5, ArrowDown: -5 }[event.key];
  if (by === undefined || event.altKey || event.ctrlKey) return;
  event.preventDefault();
  onturn((angle + by + 360) % 360);
}
</script>

<div class="flex items-center gap-3">
  <svg
    class="size-[76px] shrink-0 cursor-grab touch-none rounded-full outline-none focus-visible:outline-accent"
    viewBox="0 0 76 76"
    role="slider"
    tabindex="0"
    aria-label={label}
    aria-valuemin="0"
    aria-valuemax="360"
    aria-valuenow={angle}
    {onkeydown}
    onpointerdown={(event) => {
      event.currentTarget.setPointerCapture(event.pointerId);
      turn(event);
    }}
    onpointermove={(event) => event.buttons & 1 && turn(event)}
  >
    <circle cx={middle} cy={middle} r="36" class="fill-field stroke-line" />
    {#each points as [at] (at)}
      <line
        x1={middle + 31 * Math.cos((at * Math.PI) / 180)}
        y1={middle - 31 * Math.sin((at * Math.PI) / 180)}
        x2={middle + 36 * Math.cos((at * Math.PI) / 180)}
        y2={middle - 36 * Math.sin((at * Math.PI) / 180)}
        class="stroke-muted"
      />
    {/each}
    <line x1={middle} y1={middle} x2={x} y2={y} class="stroke-accent" stroke-width="2" />
    <circle cx={x} cy={y} r="5" class="fill-accent" />
  </svg>
  <div class="flex flex-wrap gap-1">
    {#each points as [at, name] (at)}
      <button
        type="button"
        class="rounded-ui bg-raised px-1.5 py-0.5 {Math.round(angle) === at ? 'text-normal' : 'text-muted'} hover:bg-hover hover:text-normal"
        onclick={() => onturn(at)}>{name}</button
      >
    {/each}
  </div>
</div>
