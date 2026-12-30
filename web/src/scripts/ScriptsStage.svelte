<script lang="ts">
/** The stage of the script editor: the script that shows. */
import { t } from "../controls/index.ts";
import CodeArea from "./CodeArea.svelte";
import type { ScriptEditor } from "./editor.svelte.ts";

let { editor }: { editor: ScriptEditor } = $props();
</script>

<CodeArea
  label={t("scripts.script")}
  code={editor.code}
  of="triggers"
  script={editor.script}
  awaited={editor.awaited(editor.shown?.id)}
  problem={editor.problem || editor.tree?.problem || ""}
/>
