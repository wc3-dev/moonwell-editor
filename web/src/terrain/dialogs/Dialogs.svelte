<script lang="ts">
/** The dialog of the terrain page that is open, if any. */
import type { ObjectLists } from "../../lists/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import BoundsDialog from "./BoundsDialog.svelte";
import HeightsDialog from "./HeightsDialog.svelte";
import LightFileDialog from "./LightFileDialog.svelte";
import ReplaceThingsDialog from "./ReplaceThingsDialog.svelte";
import ReplaceTilesDialog from "./ReplaceTilesDialog.svelte";
import TilesetDialog from "./TilesetDialog.svelte";

let { editor, lists }: { editor: TerrainEditor; lists: ObjectLists } = $props();

const { dialog } = $derived(editor);
const onclose = () => {
  editor.dialog = null;
};
</script>

{#if dialog === "bounds"}
  <BoundsDialog {editor} {onclose} />
{:else if dialog === "heights"}
  <HeightsDialog {editor} {onclose} />
{:else if dialog === "tileset"}
  <TilesetDialog {editor} {onclose} />
{:else if dialog === "replaceTiles"}
  <ReplaceTilesDialog {editor} {onclose} />
{:else if dialog === "replaceThings"}
  <ReplaceThingsDialog {editor} {lists} {onclose} />
{/if}
{#if editor.light.asks}<LightFileDialog light={editor.light} asks={editor.light.asks} />{/if}
