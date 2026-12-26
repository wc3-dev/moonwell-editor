<script lang="ts">
/**
 * An event, a condition or an action of the trigger that has the whole stage: a line with its category's icon and its sentence.
 * What it holds, such as the actions of an If, is in blocks under it. A double click changes it for another function.
 */
import type { FunctionView, TriggerView } from "../bridge/index.ts";
import BlockTitle from "./BlockTitle.svelte";
import CategoryIcon from "./CategoryIcon.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import FunctionLine from "./FunctionLine.svelte";
import { saysMore } from "./functions.ts";
import { functionMenu } from "./menus.ts";
import Sentence from "./Sentence.svelte";

type Props = { trigger: TriggerView; function: FunctionView; editor: TriggerEditor };

let { trigger, function: function_, editor }: Props = $props();

const { drag, functions, readOnly } = $derived(editor);
const { path, title, enabled, blocks } = $derived(function_);
const category = $derived(editor.categoryOf(function_));

function change(event: MouseEvent): void {
  if (readOnly || (event.target as HTMLElement).closest("button")) return;
  functions.askChange(trigger.id, function_);
}
</script>

<div
  class="rounded-ui"
  class:opacity-50={!enabled}
  class:shadow-[0_-2px_0_var(--accent-normal)]={drag.goesTo(trigger.id, `${path} before`)}
  class:shadow-[0_2px_0_var(--accent-normal)]={drag.goesTo(trigger.id, `${path} after`)}
  role="group"
  aria-label={title}
  data-function={function_.id}
  oncontextmenu={(event) => editor.openMenu(event, functionMenu(editor, trigger, function_))}
  ondragover={(event) => drag.overFunction(event, trigger, function_)}
>
  <div
    class="flex items-start gap-2 rounded-ui px-2 py-[3px] leading-5 text-normal hover:bg-hover"
    class:line-through={!enabled}
    class:cursor-grab={!readOnly}
    role="presentation"
    title={editor.titleOf(function_)}
    draggable={!readOnly}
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
    <div class="ml-[17px] border-l border-line pl-2">
      <BlockTitle trigger={trigger.id} function={function_} {block} {editor} />
      {#if !editor.isClosed(function_, block)}
        {#each block.functions as inner (inner.id)}
          <FunctionLine {trigger} function={inner} {editor} />
        {/each}
      {/if}
    </div>
  {/each}
</div>
