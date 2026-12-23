<script lang="ts">
/**
 * The gizmo over the things chosen (gizmo.ts), drawn by the page over the map. Only its parts take the mouse; a press on
 * one goes to the map view, which follows the drag.
 */
import type { GizmoShape, Handle } from "./gizmo.ts";

type Props = {
  shape: GizmoShape;
  /** The part being dragged. */
  held: Handle | null;
  onpress: (handle: Handle, event: PointerEvent) => void;
  onwheel: (event: WheelEvent) => void;
  oncontextmenu: (event: MouseEvent) => void;
};

let { shape, held, onpress, onwheel, oncontextmenu }: Props = $props();

const handles: Handle[] = ["turn", "x", "y", "xy"];
</script>

<svg class="pointer-events-none absolute inset-0 h-full w-full" aria-hidden="true" data-testid="gizmo">
  {#if shape.turned}<path class="turned" d={shape.turned} />{/if}
  {#each handles as handle (handle)}
    <g
      class={handle}
      class:held={held === handle}
      class:quiet={held !== null && held !== handle}
      role="presentation"
      data-handle={handle}
      onpointerdown={(event) => onpress(handle, event)}
      {onwheel}
      {oncontextmenu}
    >
      <path class="reach" d={shape[handle]} />
      <path class="line" d={shape[handle]} />
      {#if handle === "x" || handle === "y"}<path class="head" d={shape.heads[handle]} />{/if}
    </g>
  {/each}
</svg>

<style>
  g {
    --part: #f2cf63;
    cursor: move;
  }
  g.x {
    --part: #f2637e;
  }
  g.y {
    --part: #45aef5;
  }
  g.xy {
    --part: #d5d8dc;
  }
  g.turn {
    cursor: grab;
  }
  path {
    fill: none;
    stroke-linejoin: round;
  }
  .line {
    stroke: var(--part);
    stroke-width: 3;
  }
  .head {
    fill: var(--part);
    pointer-events: all;
  }
  .xy .line {
    fill: var(--part);
    fill-opacity: 0.75;
    stroke-width: 1;
  }
  /* What can be hit is wider than what is seen. */
  .reach {
    stroke: transparent;
    stroke-width: 14;
    pointer-events: stroke;
  }
  .xy .reach {
    pointer-events: all;
    stroke-width: 6;
  }
  g:hover,
  .held {
    filter: brightness(1.35);
  }
  .quiet {
    opacity: 0.35;
  }
  .turned {
    stroke: #f2cf63;
    stroke-width: 1.5;
    opacity: 0.8;
  }
</style>
