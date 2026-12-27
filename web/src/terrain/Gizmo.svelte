<script lang="ts">
/** The gizmo's parts over the map. They take no mouse: what is under it is worked out (hands/gizmo.svelte.ts). */
import { type GizmoPart, type GizmoShape, isRing, linesOf } from "./gizmo.ts";

type Props = {
  shape: GizmoShape;
  /** The part that is dragged, and the one under the mouse. */
  held: GizmoPart | null;
  over: GizmoPart | null;
};

let { shape, held, over }: Props = $props();

/** Godot's colours for the axes: east, north and up. */
const [east, north, up] = ["#f53352", "#298cf5", "#87d603"];

const all = "#e4e7ec";

const colors: Record<GizmoPart, string> = {
  ...{ up, east, north },
  ...{ x: east, y: north, z: up, xy: up },
  ...{ sizeX: east, sizeY: north, sizeZ: up, size: all },
};

/** The one on top last. */
const parts: GizmoPart[] = $derived(["up", "east", "north", ...linesOf(shape), "xy", "size"]);

const lit = $derived(held ?? over);
</script>

<svg
  class="pointer-events-none absolute inset-0 h-full w-full"
  fill="none"
  stroke-linejoin="round"
  stroke-linecap="round"
  aria-hidden="true"
>
  {#if shape.around > 0}
    <circle
      cx={shape.middle[0]}
      cy={shape.middle[1]}
      r={shape.around}
      stroke="#c8ccd4"
      stroke-width="1.5"
      opacity="0.35"
    />
  {/if}
  <polyline points={shape.turned.join(" ")} stroke="#ffffff" stroke-width="1.5" opacity="0.8" />
  {#each parts as part (part)}
    {@const color = colors[part]}
    {#if shape[part].length > 0}
      <g
        class="{lit === part ? 'brightness-135' : ''} {held && held !== part ? 'opacity-35' : ''}"
        stroke={color}
        stroke-width="3.5"
        data-part={part}
      >
        {#if part === "xy" || part === "size"}
          <polygon points={shape[part].join(" ")} fill={color} fill-opacity="0.75" stroke-width="1" />
        {:else}
          <polyline points={shape[part].join(" ")} />
          {#if !isRing(part)}
            <polygon points={shape.ends[part]?.join(" ")} fill={color} stroke="none" />
          {/if}
        {/if}
      </g>
    {/if}
  {/each}
</svg>
