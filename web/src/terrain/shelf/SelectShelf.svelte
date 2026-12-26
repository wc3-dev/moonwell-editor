<script lang="ts">
/** The shelf of the Select tools: what a paste puts down. */
import ClipboardPaste from "@lucide/svelte/icons/clipboard-paste";
import { TextButton, t } from "../../controls/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import PasteOptions from "./PasteOptions.svelte";
import ShelfParts from "./ShelfParts.svelte";

let { editor }: { editor: TerrainEditor } = $props();
</script>

<ShelfParts>
  {#snippet settings()}
    <PasteOptions {editor} />
  {/snippet}
  {#snippet picks()}
    <div>
      <TextButton onclick={editor.things.paste}>
        <ClipboardPaste size={13} />{t("menu.paste")}
      </TextButton>
    </div>
  {/snippet}
</ShelfParts>
