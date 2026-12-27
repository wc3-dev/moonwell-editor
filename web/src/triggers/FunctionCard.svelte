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
import FunctionFrame from "./FunctionFrame.svelte";
import FunctionList from "./FunctionList.svelte";
import { saysMore } from "./functions.ts";
import { toneOf } from "./looks.ts";
import Sentence from "./Sentence.svelte";

type Props = {
  trigger: TriggerView;
  function: FunctionView;
  editor: TriggerEditor;
};

let { trigger, function: function_, editor }: Props = $props();

const { drag, readOnly } = $derived(editor);
const { id } = $derived(trigger);
const { title, enabled, blocks } = $derived(function_);
</script>

<FunctionFrame
  {trigger}
  function={function_}
  {editor}
  class="rounded-[7px] border border-black bg-deep"
  apart="py-0.5"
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
    {#if !editor.isClosed(function_, block)}
      <div class="flex flex-col px-1.5 not-empty:-mt-0.5 not-empty:pb-1 [&>[data-write-line]]:my-0.5">
        <FunctionList
          {editor}
          trigger={id}
          kind={block.kind}
          parent={function_}
          branch={block.branch}
          functions={block.functions}
        >
          {#snippet row(inner)}<FunctionCard {trigger} function={inner} {editor} />{/snippet}
        </FunctionList>
      </div>
    {/if}
  {/each}
</FunctionFrame>
