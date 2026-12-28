<script lang="ts">
/** The inspector of the AI editor: the values of the line selected, or how the attacks go while none of them is. */
import { t } from "../controls/index.ts";
import { Inspector } from "../values/index.ts";
import AttackValues from "./AttackValues.svelte";
import type { AiEditor } from "./editor.svelte.ts";
import LineValues from "./LineValues.svelte";

let { editor }: { editor: AiEditor } = $props();

const { ai, list, names, spot } = $derived(editor);
const { chosen: lines, one: line } = $derived(editor.lines);
</script>

<Inspector label={t("ai.inspector")}>
  {#if ai && names && list && line !== null}
    {#key `${spot} ${line}`}
      <LineValues {editor} {ai} {names} {list} {line} />
    {/key}
  {:else if ai && list === "waves" && lines.length === 0}
    {#key spot}
      <AttackValues {editor} {ai} />
    {/key}
  {:else}
    <p class="mx-2 mt-1.5 text-muted">
      {lines.length > 1 ? t("ai.linesChosen", { count: lines.length }) : t("ai.nothingChosen")}
    </p>
  {/if}
</Inspector>
