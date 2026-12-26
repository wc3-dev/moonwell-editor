<script lang="ts">
/** The sentence of a function as World Editor has it, where each parameter is a button that opens it in the inspector. */
import type { FunctionView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

type Props = {
  /** The trigger it is in. */
  trigger: number;
  function: FunctionView;
  editor: TriggerEditor;
};

let { trigger, function: function_, editor }: Props = $props();

/** The path of its parameter that is open in the inspector, or that has the open one inside it; "" for none. */
const open = $derived.by(() => {
  const { here, parameter } = editor;
  if (here.parameter?.function !== function_.id || !parameter) return "";
  return parameter.around[1]?.path ?? parameter.held.path;
});
</script>

{#each function_.sentence as { text, parameter }, at (at)}
  {#if parameter}
    <button
      type="button"
      class="mx-px max-w-full rounded-[4px] border bg-raised px-[5px] text-left text-mono leading-[16px] outline-accent enabled:hover:border-accent {parameter.kind ===
      'none'
        ? 'border-warning text-warning'
        : 'border-line text-normal'}"
      class:outline={open === parameter.path}
      disabled={editor.readOnly}
      aria-pressed={open === parameter.path}
      data-parameter="{trigger} {parameter.path}"
      onclick={() => editor.functions.openParameter(trigger, function_, parameter.path)}>{text}</button
    >
  {:else}{text}{/if}
{/each}
