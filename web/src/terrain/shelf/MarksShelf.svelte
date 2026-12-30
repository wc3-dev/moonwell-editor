<script lang="ts">
/** The shelf of the Regions and Cameras tools: what makes a new one. */
import { TextButton, t } from "../../controls/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import ShelfParts from "./ShelfParts.svelte";

let { editor, group }: { editor: TerrainEditor; group: "regions" | "cameras" } = $props();
</script>

<ShelfParts>
  {#snippet settings()}
    {#if group === "cameras"}
      <div>
        <TextButton onclick={editor.marks.newCamera}>{t("terrain.cameraFromView")}</TextButton>
      </div>
    {:else}
      <p class="m-0 text-faint">{t("terrain.newRegion")}</p>
    {/if}
  {/snippet}
</ShelfParts>
