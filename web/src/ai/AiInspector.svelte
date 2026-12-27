<script lang="ts">
/** The inspector of the AI editor: the values of the line selected, or how the attacks go while none of them is. */
import { t } from "../controls/index.ts";
import AttackValues from "./AttackValues.svelte";
import type { AiEditor } from "./editor.svelte.ts";
import LineValues from "./LineValues.svelte";

let { editor }: { editor: AiEditor } = $props();

const { ai, here, list, names } = $derived(editor);
const { chosen: lines, one: line } = $derived(editor.lines);
</script>

<aside
  class="flex min-h-0 flex-col overflow-auto rounded-ui bg-panel px-2.5 py-2"
  aria-label={t("ai.inspector")}
>
  {#if ai && names && list && line !== null}
    {#key `${ai.entry.id} ${list} ${here.group} ${line}`}
      <fieldset class="contents" disabled={editor.readOnly}>
        <LineValues {editor} {ai} {names} {list} {line} />
      </fieldset>
    {/key}
  {:else if ai && list === "waves" && lines.length === 0}
    {#key ai.entry.id}
      <fieldset class="contents" disabled={editor.readOnly}>
        <AttackValues {editor} {ai} />
      </fieldset>
    {/key}
  {:else}
    <p class="m-0 text-muted">
      {lines.length > 1 ? t("ai.linesChosen", { count: lines.length }) : t("ai.nothingChosen")}
    </p>
  {/if}
</aside>
