<script lang="ts">
/** The sentence of a function as World Editor has it, where a click on a value turns it into a box (`ValueBox.svelte`). */
import type { FunctionView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import Value from "./Value.svelte";

type Props = {
  /** The trigger it is in. */
  trigger: number;
  function: FunctionView;
  editor: TriggerEditor;
};

let { trigger, function: function_, editor }: Props = $props();
</script>

{#each function_.sentence as { text, parameter }, at (at)}
  {#if parameter}<Value {trigger} function={function_} {parameter} {editor} />{:else}{text}{/if}
{/each}
