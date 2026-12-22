<script lang="ts">
/** The Terrain Editor's dialog that is open, if any (terrainTools.dialog): the header's menu and the map open them. */
import { terrainTools } from "../terrainTools.svelte.ts";
import BoundsDialog from "./BoundsDialog.svelte";
import HeightsDialog from "./HeightsDialog.svelte";
import PropertiesDialog from "./PropertiesDialog.svelte";
import ReplaceThingsDialog from "./ReplaceThingsDialog.svelte";
import ReplaceTilesDialog from "./ReplaceTilesDialog.svelte";
import TablesDialog from "./TablesDialog.svelte";
import TilesetDialog from "./TilesetDialog.svelte";

type Props = {
  /** The graphics mode the map is drawn in. */
  mode: string;
  /** Runs an edit after those asked before it. */
  queued: <T>(run: () => Promise<T>) => Promise<T>;
};

let { mode, queued }: Props = $props();

const onclose = () => (terrainTools.dialog = null);
</script>

{#if terrainTools.dialog === "bounds"}
  <BoundsDialog {mode} {onclose} />
{:else if terrainTools.dialog === "tileset"}
  <TilesetDialog {mode} {onclose} />
{:else if terrainTools.dialog === "replaceTiles"}
  <ReplaceTilesDialog {mode} {onclose} />
{:else if terrainTools.dialog === "replaceThings"}
  <ReplaceThingsDialog {onclose} />
{:else if terrainTools.dialog === "heights"}
  <HeightsDialog {mode} {onclose} />
{:else if terrainTools.dialog === "itemTables"}
  <TablesDialog what="items" {queued} {onclose} />
{:else if terrainTools.dialog === "randomGroups"}
  <TablesDialog what="groups" {queued} {onclose} />
{:else if terrainTools.dialog === "properties"}
  <PropertiesDialog {onclose} />
{/if}
