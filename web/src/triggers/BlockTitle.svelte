<script lang="ts">
/** The title of a block of a function, such as an If's conditions. It closes the block, and has a button that adds to it. */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import type { BlockView, FunctionView } from "../bridge/index.ts";
import AddButton from "./AddButton.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import { blockPlace } from "./functionActions.ts";
import { listMenu } from "./menus.ts";

type Props = {
  /** The trigger it is in. */
  trigger: number;
  function: FunctionView;
  block: BlockView;
  editor: TriggerEditor;
};

let { trigger, function: function_, block, editor }: Props = $props();

const { drag, functions } = $derived(editor);
const { branch, kind, title } = $derived(block);
const place = $derived(blockPlace(function_, block));
const closed = $derived(editor.isClosed(function_, block));
</script>

<div
  class="flex items-center gap-1 px-2 py-[2px] text-small text-muted"
  class:bg-accent-background={drag.goesTo(trigger, `${function_.path} block ${branch}`)}
  role="presentation"
  oncontextmenu={(event) => editor.openMenu(event, listMenu(editor, trigger, kind, place))}
  ondragover={(event) => drag.overBlock(event, trigger, function_, block)}
>
  <button
    type="button"
    class="flex items-center gap-0.5 hover:text-normal"
    aria-expanded={!closed}
    onclick={() => editor.toggleBlock(function_, block)}
  >
    {#if closed}<ChevronRight size={12} />{:else}<ChevronDown size={12} />{/if}
    {title}
  </button>
  {#if !editor.readOnly}
    <AddButton {kind} onclick={() => functions.askNew(trigger, kind, place)} />
  {/if}
</div>
