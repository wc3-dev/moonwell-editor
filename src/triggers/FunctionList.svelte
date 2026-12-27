<script lang="ts">
/** The functions of a list, one below the other, with the line that is written where it goes. */
import type { Snippet } from "svelte";
import type { FunctionKind, FunctionView } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import WriteLine from "./WriteLine.svelte";

type Props = {
  editor: TriggerEditor;
  trigger: number;
  kind: FunctionKind;
  /** The function in whose block they are; null for the trigger's own list. */
  parent?: FunctionView | null;
  branch?: number;
  functions: readonly FunctionView[];
  row: Snippet<[FunctionView]>;
};

let { editor, trigger, kind, parent = null, branch = 0, functions, row }: Props = $props();

/** The line that is written in this list; null for none. */
const writing = $derived.by(() => {
  const { writing } = editor;
  const { place } = writing ?? {};
  const isHere = place?.trigger === trigger && place.parent === (parent?.id ?? null);
  return isHere && place.kind === kind && place.branch === branch ? writing : null;
});
</script>

{#snippet line()}{#if writing}{#key writing}<WriteLine {editor} {writing} />{/key}{/if}{/snippet}

{#each functions as each (each.id)}
  {#if writing?.place.on === each.id}
    {@render line()}
  {:else}
    {@render row(each)}
    {#if writing?.place.on === null && writing.place.after === each.id}{@render line()}{/if}
  {/if}
{/each}
{#if writing && writing.place.on === null && writing.place.after === null}{@render line()}{/if}
