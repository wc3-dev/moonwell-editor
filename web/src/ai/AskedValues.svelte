<script lang="ts">
/**
 * What the condition selected asks, or the own one of the line selected: its sentence, whose parameters are a click away, and the
 * one that is open.
 */
import { tick } from "svelte";
import type { FunctionView } from "../bridge/index.ts";
import { ParameterValues, Words } from "../functions/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { asksText } from "./rows.ts";

let { editor, asks }: { editor: AiEditor; asks: FunctionView } = $props();

const { parameter } = $derived(editor);

/** Goes back out of a parameter, and from the outermost to its word in the sentence. */
async function leave(path: string): Promise<void> {
  editor.leaveParameter();
  if (editor.parameter) return;
  await tick();
  document.querySelector<HTMLElement>(`[data-word="${path}"]`)?.focus({ preventScroll: true });
}
</script>

{#if editor.readOnly}
  <p class="m-0 text-soft wrap-anywhere">{asksText(asks)}</p>
{:else if parameter}
  {@const { path } = parameter.held}
  {#key path}
    <ParameterValues
      {...parameter}
      lists={editor.lists}
      choices={editor.choicesOf(path)}
      problem={editor.choicesProblem(path)}
      onset={(way, value) => editor.setParameter(path, way, value)}
      onopen={editor.openParameter}
      onleave={() => void leave(path)}
      box={editor.valueBox}
    />
  {/key}
{:else}
  <p class="m-0 text-soft wrap-anywhere"><Words function={asks} onopen={editor.openParameter} /></p>
{/if}
