<script lang="ts">
/**
 * The map in its view, and over it: what of the map shows, the minimap, and what the mouse is on. The mouse and the keys
 * move the view (mapView/steering.ts). A click chooses what it is on, and Esc lets go of it; the numpad's . looks at it.
 */
import { t } from "../controls/index.ts";
import LayersBar from "./LayersBar.svelte";
import Minimap from "./Minimap.svelte";
import type { TerrainEditor } from "./terrain.svelte.ts";

let { editor }: { editor: TerrainEditor } = $props();

// svelte-ignore state_referenced_locally
editor.follow();

const named = $derived(editor.selected ?? editor.hovered);
let hovers = 0;

function onpointermove(event: PointerEvent): void {
  // At most once a frame: finding what is there draws the things once more.
  cancelAnimationFrame(hovers);
  hovers = requestAnimationFrame(() => {
    editor.hovered = editor.under(event);
  });
}

function onpointerleave(): void {
  cancelAnimationFrame(hovers);
  editor.hovered = null;
}

function onkeydown(event: KeyboardEvent): void {
  if (event.key === "Escape") editor.selected = null;
  else if (event.code === "NumpadDecimal") editor.lookAtPicked();
  else return;
  event.preventDefault();
}
</script>

<main class="h-full">
  <div class="relative h-full min-h-0 overflow-hidden rounded-ui bg-[#0d0d12]">
    <!-- The view's canvas takes the focus and the keys. -->
    <!-- svelte-ignore a11y_no_static_element_interactions, a11y_click_events_have_key_events -->
    <div
      class="h-full"
      {@attach editor.view.attach}
      {onpointermove}
      {onpointerleave}
      {onkeydown}
      onclick={(event) => (editor.selected = editor.under(event))}
    ></div>
    <div class="pointer-events-none absolute left-3 top-3 flex max-w-md flex-col items-start gap-1">
      {#each editor.notes as { text, warn } (text)}
        <p class="m-0 rounded-ui bg-panel/90 px-2 py-1 {warn ? 'text-warning' : 'text-muted'}">{text}</p>
      {/each}
    </div>
    <LayersBar {editor} />
    {#if editor.minimap}<Minimap {editor} />{/if}
    {#if named}
      <p
        class="pointer-events-none absolute bottom-3 left-3 m-0 max-w-[60%] truncate rounded-ui bg-panel/90 px-2 py-1 text-normal"
        aria-label={t("terrain.under")}
      >
        {named.text}{#if named.owner}<span class="text-muted">{` · ${named.owner}`}</span>{/if}
      </p>
    {/if}
  </div>
</main>
