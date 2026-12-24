<script lang="ts">
/**
 * Beside the map (mdlsvensson, 2026-11-06): how the tools in hand are set, what is chosen on the map, and what the mouse does
 * with them.
 */
import { t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import type { ToolGroup } from "../tools.svelte.ts";
import BrushDock from "./BrushDock.svelte";
import CameraDock from "./CameraDock.svelte";
import PlaceDock from "./PlaceDock.svelte";
import RegionDock from "./RegionDock.svelte";
import SelectDock from "./SelectDock.svelte";

type Props = { editor: TerrainEditor; lists: ObjectLists; group: ToolGroup };

let { editor, lists, group }: Props = $props();

const brush = t("terrain.hint.brush");
const hints: Record<ToolGroup, string> = {
  select: t("terrain.hint.select"),
  ground: brush,
  cliffs: brush,
  water: brush,
  place: t("terrain.hint.place"),
  regions: t("terrain.hint.regions"),
  cameras: t("terrain.hint.cameras"),
};
const hint = $derived.by(() => {
  if (editor.clip.pasting) return t("terrain.hint.paste");
  if (group === "select" && editor.tools.selects === "ground")
    return t("terrain.hint.selectGround");
  return hints[group];
});
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("terrain.tools")}>
  <div class="flex min-h-0 flex-1 flex-col gap-3.5 overflow-auto px-2.5 py-2">
    {#if editor.offers.problem}<p class="m-0 text-warning" role="alert">{editor.offers.problem}</p>{/if}
    {#if group === "select"}
      <SelectDock {editor} />
    {:else if group === "place"}
      <PlaceDock {editor} {lists} />
    {:else if group === "regions"}
      <RegionDock {editor} />
    {:else if group === "cameras"}
      <CameraDock {editor} />
    {:else}
      <BrushDock {editor} {group} />
    {/if}
  </div>
  <p class="m-0 border-t border-line-faint px-2.5 py-1.5 text-small text-faint">{hint}</p>
</aside>
