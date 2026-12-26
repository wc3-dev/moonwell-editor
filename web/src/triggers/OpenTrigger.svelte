<script lang="ts">
/**
 * One trigger over the whole stage (mdlsvensson, 2026-12-26): what it is, its comment, and its events, conditions and actions
 * below each other as World Editor has them. New ones come from the shelf and values from the inspector, as on the grid.
 */
import ArrowLeft from "@lucide/svelte/icons/arrow-left";
import { tick } from "svelte";
import type { TriggerView } from "../bridge/index.ts";
import { CheckRow, dialogOpen, nameWithKey, renameBox, t } from "../controls/index.ts";
import AddButton from "./AddButton.svelte";
import CommentBox from "./CommentBox.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import FunctionLine from "./FunctionLine.svelte";
import { functionIcons, listNames } from "./looks.ts";
import { addCommands, addsName, itemMenu, listMenu } from "./menus.ts";

type Props = { trigger: TriggerView; editor: TriggerEditor };

let { trigger, editor }: Props = $props();

const { drag, functions, here, readOnly } = $derived(editor);
const { id, name, enabled, initiallyOn, description } = $derived(trigger);
const item = $derived(editor.itemOf(id));
const category = $derived(editor.itemOf(item?.parent ?? -1)?.name ?? "");
const renaming = $derived(here.renaming?.id === id && here.renaming.zone === "grid");
const lists = $derived({
  event: trigger.events,
  condition: trigger.conditions,
  action: trigger.actions,
});

let element: HTMLElement | undefined = $state();

// What was put in the trigger shows, which can be a long way down it.
$effect(() => {
  const { reveals } = here;
  if (reveals === null) return;
  here.reveals = null;
  void tick().then(() => {
    element?.querySelector(`[data-function="${reveals}"]`)?.scrollIntoView({ block: "nearest" });
  });
});

/** Esc goes back to the grid, unless the shelf, a box or a dialog has its own use for it. */
function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "Escape" || event.defaultPrevented || here.goal || dialogOpen()) return;
  event.preventDefault();
  editor.showGrid();
}
</script>

<svelte:window {onkeydown} />

<div
  bind:this={element}
  class="h-full overflow-auto bg-panel px-4 py-3 text-soft"
  role="presentation"
  ondragover={(event) => drag.overGrid(event)}
  ondrop={drag.drop}
  ondragend={drag.end}
>
  <header
    class="mb-2 flex items-center gap-4"
    role="presentation"
    oncontextmenu={(event) => item && editor.openMenu(event, itemMenu(editor, item))}
  >
    <button
      type="button"
      class="flex shrink-0 items-center gap-1 rounded-ui bg-raised px-2 py-0.5 text-soft hover:bg-hover hover:text-normal"
      title={t("triggers.backTo", { name: category })}
      aria-label={t("triggers.backTo", { name: category })}
      onclick={editor.showGrid}
    >
      <ArrowLeft size={14} />
      <span class="max-w-[200px] truncate">{category}</span>
    </button>
    {#if renaming}
      <input
        class="min-w-0 flex-1 rounded-ui border border-accent bg-field px-1 py-0 text-title font-semibold text-normal outline-none"
        value={name}
        aria-label={t("triggers.name")}
        spellcheck="false"
        {@attach renameBox((name) => editor.renamed(id, name))}
      />
    {:else}
      <h2 class="m-0 min-w-0 truncate text-title font-semibold text-normal">{name}</h2>
    {/if}
    <fieldset class="m-0 ml-auto flex shrink-0 gap-4 border-0 p-0" disabled={readOnly}>
      <span title={nameWithKey(editor, t("triggers.enabled"), "enableTrigger")}>
        <CheckRow
          name={t("triggers.enabled")}
          on={enabled}
          onchange={(enabled) => void editor.setOptions(id, { enabled })}
        />
      </span>
      <span title={nameWithKey(editor, t("triggers.initiallyOn"), "initiallyOn")}>
        <CheckRow
          name={t("triggers.initiallyOn")}
          on={initiallyOn}
          onchange={(initiallyOn) => void editor.setOptions(id, { initiallyOn })}
        />
      </span>
    </fieldset>
  </header>
  <CommentBox
    value={description}
    disabled={readOnly}
    class="max-h-[6lh] min-h-[2lh]"
    onsend={(description) => editor.setOptions(id, { description })}
  />

  {#each functionIcons as [kind, Icon] (kind)}
    <section class="mt-3" aria-label={listNames[kind]} ondragover={(event) => drag.overList(event, id, kind)}>
      <div
        class="mb-1 flex items-center gap-2 rounded-ui px-2 py-1 font-semibold text-normal {drag.goesTo(id, kind)
          ? 'bg-accent-background'
          : 'bg-raised'}"
        role="presentation"
        oncontextmenu={(event) => editor.openMenu(event, listMenu(editor, id, kind))}
      >
        <span class="shrink-0 text-muted"><Icon size={15} /></span>
        {listNames[kind]}
        {#if !readOnly}
          <AddButton
            {kind}
            title={nameWithKey(editor, addsName(kind), addCommands[kind])}
            onclick={() => functions.askNew(id, kind)}
          />
        {/if}
      </div>
      <div class="min-h-5 pl-4">
        {#each lists[kind] as each (each.id)}
          <FunctionLine {trigger} function={each} {editor} />
        {/each}
      </div>
    </section>
  {/each}
</div>
