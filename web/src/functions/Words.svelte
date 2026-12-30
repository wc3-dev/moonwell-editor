<script lang="ts">
/** The sentence of a function, whose parameters are a click away. */
import type { FunctionView } from "../bridge/index.ts";
import Word from "./Word.svelte";

type Props = {
  function: FunctionView;
  /** The path of the parameter that is open; "" for none. */
  open?: string;
  onopen: (path: string) => void;
};

let { function: function_, open = "", onopen }: Props = $props();
</script>

{#each function_.sentence as { text, parameter }, index (index)}
  {#if parameter}<Word {parameter} {open} {onopen} />{:else}{text}{/if}
{/each}
