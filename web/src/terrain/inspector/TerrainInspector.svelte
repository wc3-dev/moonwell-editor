<script lang="ts">
/** The inspector of the terrain page: the values of what is chosen on the map, or the map's own. */
import { type Shell, t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import { Inspector } from "../../values/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import CameraValues from "./CameraValues.svelte";
import ChosenThings from "./ChosenThings.svelte";
import GroundValues from "./GroundValues.svelte";
import LightPointValues from "./LightPointValues.svelte";
import MapValues from "./MapValues.svelte";
import RegionValues from "./RegionValues.svelte";
import TableValues from "./TableValues.svelte";

type Props = {
  editor: TerrainEditor;
  lists: ObjectLists;
  shell: Pick<Shell, "facts" | "showObject">;
};

let { editor, lists, shell }: Props = $props();

const { area, camera, regions, things } = $derived(editor.chosen);
const { itemTable, randomGroup } = $derived(editor.tables);
</script>

<Inspector label={t("terrain.inspector")}>
  {#if things.length > 0}
    <ChosenThings {editor} {lists} {shell} />
  {:else if regions.length > 0}
    <RegionValues {editor} {regions} />
  {:else if camera}
    <CameraValues {editor} {camera} />
  {:else if area}
    <GroundValues {editor} {area} />
  {:else if itemTable}
    {#key itemTable.number}<TableValues {editor} {lists} table={itemTable} />{/key}
  {:else if randomGroup}
    {#key randomGroup.number}<TableValues {editor} {lists} group={randomGroup} />{/key}
  {:else if editor.light.chosen}
    <LightPointValues {editor} chosen={editor.light.chosen} />
  {:else}
    <MapValues {shell} folding={editor.folding} />
  {/if}
</Inspector>
