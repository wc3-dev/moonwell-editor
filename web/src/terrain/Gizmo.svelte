<script lang="ts">
/** The gizmo's parts over the map. They take no mouse: what is under it is worked out (hands/gizmo.svelte.ts). */
import type { GizmoPart, GizmoShape } from "./gizmo.ts";

type Props = {
  shape: GizmoShape;
  /** The part that is dragged, and the one under the mouse. */
  held: GizmoPart | null;
  over: GizmoPart | null;
};

let { shape, held, over }: Props = $props();

/** Godot's colours for the axes: east, north and up. */
const [east, north, up] = ["#f53352", "#298cf5", "#87d603"];

/** The one on top last. */
const colors: [GizmoPart, string][] = [
  ["up", up],
  ["east", east],
  ["north", north],
  ["x", east],
  ["y", north],
  ["xy", up],
];

const lit = $derived(held ?? over);
</script>

<svg
  class="pointer-events-none absolute inset-0 h-full w-full"
  fill="none"
  stroke-linejoin="round"
  stroke-linecap="round"
  aria-hidden="true"
>
  <circle
    cx={shape.middle[0]}
    cy={shape.middle[1]}
    r={shape.around}
    stroke="#c8ccd4"
    stroke-width="1.5"
    opacity="0.35"
  />
  <polyline points={shape.turned.join(" ")} stroke="#ffffff" stroke-width="1.5" opacity="0.8" />
  {#each colors as [part, color] (part)}
    {#if shape[part].length > 0}
      <g
        class="{lit === part ? 'brightness-135' : ''} {held && held !== part ? 'opacity-35' : ''}"
        stroke={color}
        stroke-width="3.5"
        data-part={part}
      >
        {#if part === "x" || part === "y"}
          <polyline points={shape[part].join(" ")} />
          <polygon points={shape.heads[part].join(" ")} fill={color} stroke="none" />
        {:else if part === "xy"}
          <polygon points={shape.xy.join(" ")} fill={color} fill-opacity="0.75" stroke-width="1" />
        {:else}
          <polyline points={shape[part].join(" ")} />
        {/if}
      </g>
    {/if}
  {/each}
</svg>
