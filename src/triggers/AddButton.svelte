<script lang="ts">
/** The button at the end of a list's title that adds a function to it. There is none where nothing can be changed. */
import Plus from "@lucide/svelte/icons/plus";
import type { FunctionKind, FunctionPlace } from "../bridge/index.ts";
import { nameWithKey } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { addCommands, addsName } from "./menus.ts";

type Props = {
  editor: TriggerEditor;
  trigger: number;
  kind: FunctionKind;
  /** The block of a function that it adds to; without one, the trigger's own list, which has a command too. */
  place?: FunctionPlace;
};

let { editor, trigger, kind, place }: Props = $props();

const name = $derived(addsName(kind));
const title = $derived(
  place || kind === "call" ? name : nameWithKey(editor, name, addCommands[kind]),
);
</script>

{#if !editor.readOnly}
  <button
    type="button"
    class="ml-auto rounded-[4px] bg-raised p-px text-normal hover:bg-accent hover:text-deep"
    {title}
    aria-label={name}
    onclick={() => editor.functions.askNew(trigger, kind, place)}
  >
    <Plus size={11} />
  </button>
{/if}
