<script lang="ts">
/**
 * An event, a condition or an action of the trigger: a line with its category's icon and its sentence.
 * What it holds, such as the actions of an If, is in blocks under it. A double click changes it for another function.
 */
import type { FunctionView, TriggerView } from "../bridge/index.ts";
import BlockTitle from "./BlockTitle.svelte";
import CategoryIcon from "./CategoryIcon.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import FunctionFrame from "./FunctionFrame.svelte";
import FunctionLine from "./FunctionLine.svelte";
import FunctionList from "./FunctionList.svelte";
import { saysMore } from "./functions.ts";
import Sentence from "./Sentence.svelte";

type Props = { trigger: TriggerView; function: FunctionView; editor: TriggerEditor };

let { trigger, function: function_, editor }: Props = $props();

const { drag, functions, readOnly } = $derived(editor);
const { title, enabled, blocks } = $derived(function_);
const category = $derived(editor.categoryOf(function_));
const isLit = $derived(editor.here.line === function_.id && !editor.writing);

function change(event: MouseEvent): void {
  if (readOnly || (event.target as HTMLElement).closest("button, input, textarea")) return;
  functions.askChange(trigger.id, function_);
}
</script>

<FunctionFrame {trigger} function={function_} {editor} class="rounded-ui">
  <div
    class="group/line flex items-start gap-2 rounded-ui px-2 py-[3px] leading-5 text-normal {isLit
      ? 'bg-hover group-focus-within/lines:bg-selection'
      : 'hover:bg-hover'}"
    class:line-through={!enabled}
    class:cursor-grab={!readOnly}
    role="presentation"
    data-line={function_.id}
    data-lit={isLit || undefined}
    title={editor.titleOf(function_)}
    draggable={!readOnly}
    onpointerdown={() => {
      editor.here.line = function_.id;
    }}
    ondblclick={change}
    ondragstart={(event) => drag.start(event, trigger.id, function_)}
  >
    <CategoryIcon path={category?.icon ?? ""} class="mt-0.5 size-4" />
    <p class="m-0 min-w-0 flex-1 wrap-anywhere">
      {#if category?.shown}<span class="text-muted">{category.title} - </span>{/if}
      {#if saysMore(function_)}<Sentence trigger={trigger.id} function={function_} {editor} />{:else}{title}{/if}
    </p>
  </div>

  {#each blocks as block (block.branch)}
    <div class="ml-6">
      <BlockTitle trigger={trigger.id} function={function_} {block} {editor} />
      {#if !editor.isClosed(function_, block)}
        <!-- Each block has a line of its own from its title down, so that what is in it shows as one. -->
        <div class="ml-[9.5px] border-l border-faint/50 pl-2">
          <FunctionList
            {editor}
            trigger={trigger.id}
            kind={block.kind}
            parent={function_}
            branch={block.branch}
            functions={block.functions}
          >
            {#snippet row(inner)}<FunctionLine {trigger} function={inner} {editor} />{/snippet}
          </FunctionList>
        </div>
      {/if}
    </div>
  {/each}
</FunctionFrame>
