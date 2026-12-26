<script lang="ts">
/**
 * An event, a condition or an action: a small card with its category's icon and its title, then World Editor's sentence,
 * where each parameter is a button that opens it. A function that holds others, such as an If or a loop, has their cards in
 * blocks under it. It is dragged by its title bar (mdlsvensson, 2026-10-31).
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import type { FunctionView, TriggerView } from "../bridge/index.ts";
import type { MenuItem } from "../controls/index.ts";
import { Picture } from "../lists/index.ts";
import AddButton from "./AddButton.svelte";
import type { FunctionDrag } from "./drag.svelte.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import FunctionCard from "./FunctionCard.svelte";
import { blockPlace } from "./functionActions.ts";
import { toneOf } from "./looks.ts";
import { functionMenu, listMenu } from "./menus.ts";

type Props = {
  trigger: TriggerView;
  function: FunctionView;
  editor: TriggerEditor;
  drag: FunctionDrag;
};

let { trigger, function: function_, editor, drag }: Props = $props();

const { functions, here, readOnly } = $derived(editor);
const { id } = $derived(trigger);
const { path, title, enabled, sentence, blocks } = $derived(function_);

// What holds others and has no parameter says no more in its sentence than in its title.
const says = $derived(blocks.length === 0 || sentence.some(({ parameter }) => parameter));

/** The path of its parameter that is open in the inspector, or that has the open one inside it; "" for none. */
const open = $derived.by(() => {
  const { parameter } = editor;
  if (here.parameter?.function !== function_.id || !parameter) return "";
  return parameter.around[1]?.path ?? parameter.held.path;
});

function openMenu(event: MouseEvent, items: MenuItem[]): void {
  event.preventDefault();
  event.stopPropagation();
  here.menu = { items, at: { x: event.clientX, y: event.clientY } };
}
</script>

<div
  class="rounded-[7px] border border-black bg-deep"
  class:opacity-50={!enabled}
  class:shadow-[0_-2px_0_var(--accent-normal)]={drag.goesTo(id, `${path} before`)}
  class:shadow-[0_2px_0_var(--accent-normal)]={drag.goesTo(id, `${path} after`)}
  role="group"
  aria-label={title}
  data-function={function_.id}
  oncontextmenu={(event) => openMenu(event, functionMenu(editor, trigger, function_))}
  ondragover={(event) => drag.overFunction(event, trigger, function_)}
>
  <div
    class="flex items-center gap-1.5 rounded-t-[6px] px-2 py-[3px] font-medium text-white {toneOf(function_)}"
    class:line-through={!enabled}
    class:cursor-grab={!readOnly}
    role="presentation"
    title={editor.titleOf(function_)}
    draggable={!readOnly}
    ondblclick={() => !readOnly && functions.askChange(id, function_)}
    ondragstart={(event) => drag.start(event, id, function_)}
  >
    <Picture path={editor.icons.get(function_.category) ?? ""} class="size-[14px]" />
    <span class="truncate">{title}</span>
  </div>

  {#if says}
    <div class="px-2 pt-[3px] pb-[5px] leading-5 text-normal">
      {#each sentence as { text, parameter }, at (at)}
        {#if parameter}
          <button
            type="button"
            class="mx-px max-w-full rounded-[4px] border bg-raised px-[5px] text-left text-mono leading-[16px] outline-accent enabled:hover:border-accent {parameter.kind ===
            'none'
              ? 'border-warning text-warning'
              : 'border-line text-normal'}"
            class:outline={open === parameter.path}
            disabled={readOnly}
            aria-pressed={open === parameter.path}
            data-parameter="{id} {parameter.path}"
            onclick={() => functions.openParameter(id, function_, parameter.path)}>{text}</button
          >
        {:else}{text}{/if}
      {/each}
    </div>
  {/if}

  {#each blocks as block (block.branch)}
    {@const { branch, kind } = block}
    {@const key = `${function_.id} ${branch}`}
    {@const closed = here.closed[key] ?? false}
    <div
      class="flex items-center gap-1 px-2 py-[2px] text-small text-muted"
      class:bg-accent-background={drag.goesTo(id, `${path} block ${branch}`)}
      role="presentation"
      oncontextmenu={(event) =>
        openMenu(event, listMenu(editor, id, kind, blockPlace(function_, block)))}
      ondragover={(event) => drag.overBlock(event, id, function_, block)}
    >
      <button
        type="button"
        class="flex items-center gap-0.5 hover:text-normal"
        aria-expanded={!closed}
        onclick={() => (here.closed[key] = !closed)}
      >
        {#if closed}<ChevronRight size={12} />{:else}<ChevronDown size={12} />{/if}
        {block.title}
      </button>
      {#if !readOnly}
        <AddButton {kind} onclick={() => functions.askNew(id, kind, blockPlace(function_, block))} />
      {/if}
    </div>
    {#if !closed && block.functions.length > 0}
      <div class="flex flex-col gap-1 px-1.5 pb-1.5">
        {#each block.functions as inner (inner.id)}
          <FunctionCard {trigger} function={inner} {editor} {drag} />
        {/each}
      </div>
    {/if}
  {/each}
</div>
