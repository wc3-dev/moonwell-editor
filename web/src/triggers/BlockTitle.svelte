<script lang="ts">
/** The title of a block of a function, such as an If's conditions. It closes the block, and has a button that adds to it. */

import type { BlockView, FunctionView } from "../bridge/index.ts";
import { icons } from "../controls/index.ts";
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

const { drag } = $derived(editor);
const { branch, kind, title } = $derived(block);
const place = $derived(blockPlace(function_, block));
const closed = $derived(editor.isClosed(function_, block));
</script>

<div
  class="flex items-center gap-2 py-[3px] pr-2 pl-1 text-soft"
  class:bg-accent-background={drag.goesTo(trigger, `${function_.path} block ${branch}`)}
  role="presentation"
  oncontextmenu={(event) => editor.openMenu(event, listMenu(editor, trigger, kind, place))}
  ondragover={(event) => drag.overBlock(event, trigger, function_, block)}
>
  <button
    type="button"
    class="flex items-center gap-1 font-semibold hover:text-normal"
    aria-expanded={!closed}
    onclick={() => editor.toggleBlock(function_, block)}
  >
    {#if closed}<icons.chevronRight size={12} />{:else}<icons.chevronDown size={12} />{/if}
    {title}
  </button>
  <AddButton {editor} {trigger} {kind} {place} />
</div>
