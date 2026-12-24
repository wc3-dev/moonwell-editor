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

/** The one on top last. */
const colors: [GizmoPart, string][] = [
  ["turn", "#f2cf63"],
  ["x", "#f2637e"],
  ["y", "#45aef5"],
  ["xy", "#d5d8dc"],
];

const lit = $derived(held ?? over);
</script>

<svg
  class="pointer-events-none absolute inset-0 h-full w-full"
  fill="none"
  stroke-linejoin="round"
  aria-hidden="true"
>
  <polyline points={shape.turned.join(" ")} stroke="#f2cf63" stroke-width="1.5" opacity="0.8" />
  {#each colors as [part, color] (part)}
    <g
      class="{lit === part ? 'brightness-135' : ''} {held && held !== part ? 'opacity-35' : ''}"
      stroke={color}
      stroke-width="3"
      data-part={part}
    >
      {#if part === "x" || part === "y"}
        <polyline points={shape[part].join(" ")} />
        <polygon points={shape.heads[part].join(" ")} fill={color} stroke="none" />
      {:else if part === "xy"}
        <polygon points={shape.xy.join(" ")} fill={color} fill-opacity="0.75" stroke-width="1" />
      {:else}
        <polygon points={shape.turn.join(" ")} />
      {/if}
    </g>
  {/each}
</svg>
