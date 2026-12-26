<script lang="ts">
/** The toolbar of the script editor: the language that the map's scripts are in. World Editor's settings of the map choose it. */
import { t } from "../controls/index.ts";
import type { ScriptEditor } from "./editor.svelte.ts";

let { editor }: { editor: ScriptEditor } = $props();

const { tree } = $derived(editor);
</script>

{#if tree}
  <span
    class="ml-auto rounded-ui border border-line px-1.5 font-mono text-mono text-muted"
    title={t("scripts.languageHint")}
  >
    {tree.language === "lua" ? t("scripts.lua") : t("scripts.jass")}
  </span>
{/if}
