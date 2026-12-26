<script lang="ts">
/** The inspector of the trigger editor: the parameter that is open, or the variable selected. */
import { t } from "../controls/index.ts";
import { ParameterValues } from "../functions/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import VariableValues from "./VariableValues.svelte";

let { editor }: { editor: TriggerEditor } = $props();

const { catalog, functions, parameter, readOnly, variable } = $derived(editor);

/** Puts the cursor in the box, once the user asks for the value. */
function firstBox(box: HTMLInputElement | HTMLTextAreaElement): void {
  if (!editor.asksValue) return;
  editor.asksValue = false;
  box.focus();
  box.select();
}

/** Goes back to the parameter around the one that is open, and from the outermost to its word on the card. */
function leave(trigger: number, path: string): void {
  const word = `[data-parameter="${trigger} ${path}"]`;
  if (!functions.closeParameter()) {
    document.querySelector<HTMLElement>(word)?.focus({ preventScroll: true });
  }
}
</script>

<aside
  class="flex min-h-0 flex-col overflow-auto rounded-ui bg-panel px-2.5 py-2"
  aria-label={t("triggers.inspector")}
>
  {#if parameter}
    {@const { trigger, held } = parameter}
    {#key `${trigger} ${held.path}`}
      <ParameterValues
        {held}
        function={parameter.function}
        around={parameter.around}
        lists={editor.lists}
        choices={editor.choicesOf(trigger, held.path)}
        problem={editor.choicesProblem(trigger, held.path)}
        onset={(way, value) => functions.setParameter(trigger, held.path, way, value)}
        onopen={functions.openBeside}
        onleave={() => leave(trigger, held.path)}
        onpick={editor.pick ? (what) => functions.pick(trigger, held.path, what) : undefined}
        box={firstBox}
      />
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
