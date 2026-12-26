<script lang="ts">
/** The inspector of the trigger editor: the parameter that is open, or the variable selected. */
import { t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import ParameterValues from "./ParameterValues.svelte";
import VariableValues from "./VariableValues.svelte";

let { editor }: { editor: TriggerEditor } = $props();

const { catalog, parameter, readOnly, variable } = $derived(editor);
</script>

<aside
  class="flex min-h-0 flex-col overflow-auto rounded-ui bg-panel px-2.5 py-2"
  aria-label={t("triggers.inspector")}
>
  {#if parameter}
    {#key `${parameter.trigger} ${parameter.held.path}`}
      <ParameterValues {editor} {...parameter} />
    {/key}
  {:else if catalog && variable.now}
    {#key variable.now.id}
      <fieldset class="contents" disabled={readOnly}>
        <VariableValues {editor} {catalog} variable={variable.now} />
      </fieldset>
    {/key}
  {:else}
    <p class="m-0 text-muted">{t(readOnly ? "triggers.inspectorOff" : "triggers.inspectorEmpty")}</p>
  {/if}
</aside>
