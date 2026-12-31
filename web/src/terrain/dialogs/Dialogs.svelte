<script lang="ts">
/** The dialog of the terrain page that is open, if any. */
import type { ObjectLists } from "../../lists/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import FindReplaceDialog from "./FindReplaceDialog.svelte";
import HeightsDialog from "./HeightsDialog.svelte";
import LightFileDialog from "./LightFileDialog.svelte";

let { editor, lists }: { editor: TerrainEditor; lists: ObjectLists } = $props();

const { dialog } = $derived(editor);
const onclose = () => {
  editor.dialog = null;
};
</script>

{#if dialog === "heights"}
  <HeightsDialog {editor} {onclose} />
{:else if dialog === "findReplace"}
  <FindReplaceDialog {editor} {lists} {onclose} />
{/if}
{#if editor.light.asks}<LightFileDialog light={editor.light} asks={editor.light.asks} />{/if}
