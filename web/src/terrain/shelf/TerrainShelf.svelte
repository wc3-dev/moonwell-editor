<script lang="ts">
/** The shelf of the terrain page: how the tool in hand is set, and what the next click makes with it. */
import { t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import { groupLooks } from "../looks.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import BrushShelf from "./BrushShelf.svelte";
import LightShelf from "./LightShelf.svelte";
import MarksShelf from "./MarksShelf.svelte";
import PlaceShelf from "./PlaceShelf.svelte";
import SelectShelf from "./SelectShelf.svelte";

let { editor, lists }: { editor: TerrainEditor; lists: ObjectLists } = $props();

const { group } = $derived(editor.tools);
const selects = $derived(group === "select" || group === "selectArea");
// The Select tools need none of what the map offers, nor does its light.
const problem = $derived.by(() => {
  if (group === "light") return editor.light.problem;
  return selects ? "" : editor.offers.problem;
});
</script>

<section
  class="flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui bg-panel"
  aria-label={t("terrain.shelf", { tool: groupLooks[group].name })}
>
  {#if problem}
    <p class="m-0 px-2.5 pt-2 text-warning" role="alert">{problem}</p>
  {/if}
  <div class="flex min-h-0 flex-1">
    {#if group === "select" || group === "selectArea"}
      <SelectShelf {editor} />
    {:else if group === "place"}
      <PlaceShelf {editor} {lists} />
    {:else if group === "regions" || group === "cameras"}
      <MarksShelf {editor} {group} />
    {:else if group === "light"}
      <LightShelf {editor} />
    {:else}
      <BrushShelf {editor} {group} />
    {/if}
  </div>
</section>
