<script lang="ts">
/** The stage of the script editor: the script that shows. */
import { t } from "../controls/index.ts";
import CodeArea from "./CodeArea.svelte";
import type { ScriptEditor } from "./editor.svelte.ts";

let { editor }: { editor: ScriptEditor } = $props();
</script>

{#if editor.empty}
  <section
    class="grid min-h-0 min-w-0 place-items-center overflow-hidden rounded-ui bg-panel p-6"
    aria-label={t("scripts.script")}
  >
    <p class="m-0 max-w-md text-center text-muted">{t("scripts.empty")}</p>
  </section>
{:else}
  <CodeArea
    label={t("scripts.script")}
    code={editor.code}
    of="triggers"
    script={editor.script}
    problem={editor.problem || editor.tree?.problem || ""}
  />
{/if}
