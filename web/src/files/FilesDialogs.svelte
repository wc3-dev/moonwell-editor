<script lang="ts">
/** What the files' page asks the user now. It can be asked over another page, which has files brought in. */
import type { FilesEditor } from "./editor.svelte.ts";
import FilesQuestions from "./FilesQuestions.svelte";

let { editor }: { editor: FilesEditor } = $props();
</script>

{#if editor.question}
  {#key editor.question}<FilesQuestions {editor} question={editor.question} />{/key}
{/if}
