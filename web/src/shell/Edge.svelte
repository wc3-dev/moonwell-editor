<script lang="ts">
/**
 * The edge of an area on the side of the stage, in the gap between them: a drag gives it another size, in
 * steps, a double click its usual one.
 */
import { type AreaName, t } from "../controls/index.ts";
import { type Areas, areaNames } from "./areas.svelte.ts";

let { areas, area }: { areas: Areas; area: AreaName } = $props();

const places: Record<AreaName, string> = {
  contents: "inset-y-0 -right-1 w-1 cursor-col-resize",
  inspector: "inset-y-0 -left-1 w-1 cursor-col-resize",
  shelf: "inset-x-0 -top-1 h-1 cursor-row-resize",
};

let drag = $state.raw<{ from: number; size: number } | null>(null);

const along = ({ clientX, clientY }: PointerEvent) => (area === "shelf" ? clientY : clientX);

function down(event: PointerEvent & { currentTarget: HTMLElement }): void {
  if (event.button !== 0) return;
  event.currentTarget.setPointerCapture(event.pointerId);
  // A small window may show it smaller than it was made.
  const { width = 0, height = 0 } =
    event.currentTarget.parentElement?.getBoundingClientRect() ?? {};
  drag = { from: along(event), size: (area === "shelf" ? height : width) || areas.size(area) };
}

function move(event: PointerEvent): void {
  if (!drag) return;
  const by = along(event) - drag.from;
  areas.resize(area, drag.size + (area === "contents" ? by : -by));
}

/** The button was let go, or the browser took the pointer away, as it does when the window loses the focus. */
function end(): void {
  if (!drag) return;
  drag = null;
  areas.keep(area);
}
</script>

<!-- svelte-ignore a11y_no_static_element_interactions -->
<div
  class="absolute z-20 hover:bg-accent/60 {places[area]} {drag ? 'bg-accent' : ''}"
  title={t("areas.resize", { area: areaNames[area] })}
  onpointerdown={down}
  onpointermove={move}
  onpointerup={end}
  onpointercancel={end}
  onlostpointercapture={end}
  ondblclick={() => areas.reset(area)}
></div>
