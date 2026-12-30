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

const { condition } = $derived(editor);
const { parameter } = $derived(condition);

/** Goes back out of a parameter, and from the outermost to its word in the sentence. */
async function leave(path: string): Promise<void> {
  condition.leaveParameter();
  if (condition.parameter) return;
  await tick();
  document.querySelector<HTMLElement>(`[data-word="${path}"]`)?.focus({ preventScroll: true });
}
</script>

{#if editor.readOnly}
  <p class="m-0 text-soft wrap-anywhere">{asksText(asks)}</p>
{:else if parameter}
  {@const { held: { path }, function: { id } } = parameter}
  {#key `${id} ${path}`}
    <ParameterValues
      {...parameter}
      lists={editor.lists}
      choices={condition.choicesOf(path)}
      problem={condition.choicesProblem(path)}
      onset={(way, value) => condition.setParameter(path, id, way, value)}
      onopen={condition.openParameter}
      onleave={() => void leave(path)}
      box={condition.valueBox}
    />
  {/key}
{:else}
  <p class="m-0 text-soft wrap-anywhere"><Words function={asks} onopen={condition.openParameter} /></p>
{/if}
