<script lang="ts">
/**
 * An event, a condition or an action: a small card with its category's icon and its title, then World Editor's sentence,
 * where each parameter is a button that opens it. A function that holds others, such as an If or a loop, has their cards in
 * blocks under it. It is dragged by its title bar (mdlsvensson, 2026-10-31).
 */
import type { FunctionView, TriggerView } from "../bridge/index.ts";
import BlockTitle from "./BlockTitle.svelte";
import CategoryIcon from "./CategoryIcon.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import FunctionCard from "./FunctionCard.svelte";
import { saysMore } from "./functions.ts";
import { toneOf } from "./looks.ts";
import { functionMenu } from "./menus.ts";
import Sentence from "./Sentence.svelte";

type Props = {
  trigger: TriggerView;
  function: FunctionView;
  editor: TriggerEditor;
};

let { trigger, function: function_, editor }: Props = $props();

const { drag, readOnly } = $derived(editor);
const { id } = $derived(trigger);
const { path, title, enabled, blocks } = $derived(function_);
</script>

<div
  class="rounded-[7px] border border-black bg-deep"
  class:opacity-50={!enabled}
  class:shadow-[0_-2px_0_var(--accent-normal)]={drag.goesTo(id, `${path} before`)}
  class:shadow-[0_2px_0_var(--accent-normal)]={drag.goesTo(id, `${path} after`)}
  role="group"
  aria-label={title}
  data-function={function_.id}
  oncontextmenu={(event) => editor.openMenu(event, functionMenu(editor, trigger, function_))}
  ondragover={(event) => drag.overFunction(event, trigger, function_)}
>
  <div
    class="flex items-center gap-1.5 rounded-t-[6px] px-2 py-[3px] font-medium text-white {toneOf(function_)}"
    class:line-through={!enabled}
    class:cursor-grab={!readOnly}
    role="presentation"
    title={editor.titleOf(function_)}
    draggable={!readOnly}
    ondragstart={(event) => drag.start(event, id, function_)}
  >
    <CategoryIcon path={editor.icons.get(function_.category) ?? ""} plain class="size-[14px]" />
    <span class="truncate">{title}</span>
  </div>

  {#if saysMore(function_)}
    <div class="px-2 pt-[3px] pb-[5px] leading-5 text-normal">
      <Sentence trigger={id} function={function_} {editor} />
    </div>
  {/if}

  {#each blocks as block (block.branch)}
    <BlockTitle trigger={id} function={function_} {block} {editor} />
    {#if !editor.isClosed(function_, block) && block.functions.length > 0}
      <div class="flex flex-col gap-1 px-1.5 pb-1.5">
        {#each block.functions as inner (inner.id)}
          <FunctionCard {trigger} function={inner} {editor} />
        {/each}
      </div>
    {/if}
  {/each}
</div>
