<script lang="ts">
/**
 * A card of a category's grid (mdlsvensson, 2026-10-31). A trigger is the outer card: its events, conditions and actions are
 * cards inside it and are never loose. Comments, variables and scripts are cards too, and a category in this one is a small
 * card that a double click opens. The grid moves a card by its title bar, marked `data-grip`, except by what is `nodrag` on it.
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import Play from "@lucide/svelte/icons/play";
import Power from "@lucide/svelte/icons/power";
import SquareArrowOutUpRight from "@lucide/svelte/icons/square-arrow-out-up-right";
import type { CardView, FunctionKind, FunctionView, TriggerView } from "../bridge/index.ts";
import { nameWithKey, renameBox, t, tCount } from "../controls/index.ts";
import { isScript } from "../scripts/index.ts";
import AddButton from "./AddButton.svelte";
import CommentBox from "./CommentBox.svelte";
import type { FunctionDrag } from "./drag.svelte.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import FunctionCard from "./FunctionCard.svelte";
import { itemIcons, itemTones } from "./looks.ts";
import { addCommands, addsName, itemMenu, listMenu } from "./menus.ts";
import ScriptBox from "./ScriptBox.svelte";

type Props = {
  card: CardView;
  editor: TriggerEditor;
  drag: FunctionDrag;
  onfold: (folded: boolean) => void;
};

let { card, editor, drag, onfold }: Props = $props();

const { here, functions, readOnly } = $derived(editor);
const { id, kind, name, trigger, variable } = $derived(card);
const Icon = $derived(itemIcons[kind]);
const folded = $derived(card.place?.folded ?? false);
const renaming = $derived(here.renaming?.id === id && here.renaming.zone === "grid");
const commenting = $derived(here.commenting[id] ?? false);

// The selection shows strong while the user is on the grid, and else faintly, as in the tree.
const outline = $derived.by(() => {
  if (editor.item?.id !== id) return "";
  return here.zone === "grid"
    ? "outline-2 outline-offset-1 outline-[#f0a020]"
    : "outline-1 outline-offset-1 outline-[#f0a020]/50";
});

const variableText = $derived.by(() => {
  if (!variable) return "";
  const { typeTitle, isArray, size, initial, initialText } = variable;
  const type = isArray ? `${typeTitle} [${size}]` : typeTitle;
  return initial ? `${type} · ${initialText}` : type;
});

function open(): void {
  if (isScript(card)) editor.openScript(id);
  else editor.select(id, true);
}

function openMenu(event: MouseEvent): void {
  event.preventDefault();
  const item = editor.itemOf(id);
  if (!item) return;
  editor.select(id);
  here.menu = { items: itemMenu(editor, item, card), at: { x: event.clientX, y: event.clientY } };
}

function openListMenu(event: MouseEvent, kind: FunctionKind): void {
  event.preventDefault();
  event.stopPropagation();
  here.menu = { items: listMenu(editor, id, kind), at: { x: event.clientX, y: event.clientY } };
}
</script>

{#snippet tool(name: string, Icon: typeof Power, act: () => unknown, on?: boolean)}
  <button
    type="button"
    class="nodrag rounded-[4px] p-0.5 enabled:hover:bg-white/15 {on === false ? 'text-white/40' : 'text-white'}"
    title={name}
    aria-label={name}
    aria-pressed={on}
    disabled={on !== undefined && readOnly}
    onclick={() => void act()}
  >
    <Icon size={12} />
  </button>
{/snippet}

{#snippet list(trigger: TriggerView, title: string, kind: keyof typeof addCommands, held: FunctionView[])}
  <section class="px-[7px] pt-[5px]" aria-label={title} ondragover={(event) => drag.overList(event, id, kind)}>
    <div
      class="flex items-center px-0.5 pb-[3px] text-small {drag.goesTo(id, kind) ? 'text-normal' : 'text-muted'}"
      role="presentation"
      oncontextmenu={(event) => openListMenu(event, kind)}
    >
      {title}
      {#if !readOnly}
        <AddButton
          {kind}
          title={nameWithKey(editor, addsName(kind), addCommands[kind])}
          onclick={() => functions.askNew(id, kind)}
        />
      {/if}
    </div>
    <div class="flex flex-col gap-1">
      {#each held as each (each.id)}
        <FunctionCard {trigger} function={each} {editor} {drag} />
      {/each}
    </div>
  </section>
{/snippet}

<div
  class="rounded-[8px] border border-black bg-panel text-soft {outline}"
  role="group"
  aria-label={name}
  onpointerdown={(event) => event.button === 0 && editor.select(id)}
  oncontextmenu={openMenu}
>
  <div
    class="flex items-center gap-1 rounded-t-[7px] px-1.5 py-[5px] font-medium text-white {itemTones[kind]}"
    class:opacity-60={trigger?.enabled === false}
    class:rounded-b-[7px]={folded}
    class:cursor-grab={!readOnly}
    data-grip
    role="presentation"
    ondblclick={(event) => {
      if (!(event.target as HTMLElement).closest(".nodrag")) open();
    }}
  >
    {#if kind !== "category"}
      {@const folds = folded ? t("triggers.unfold") : t("triggers.fold")}
      <button
        type="button"
        class="nodrag shrink-0 text-white/70 hover:text-white"
        title={folds}
        aria-label={folds}
        aria-expanded={!folded}
        onclick={() => onfold(!folded)}
      >
        {#if folded}<ChevronRight size={13} />{:else}<ChevronDown size={13} />{/if}
      </button>
    {/if}
    <Icon size={13} class="shrink-0" />
    {#if renaming}
      <input
        class="nodrag min-w-0 flex-1 rounded-[3px] border border-accent bg-deep px-1 py-0 font-medium text-normal outline-none"
        value={name}
        aria-label={t("triggers.name")}
        spellcheck="false"
        {@attach renameBox((name) => editor.renamed(id, name))}
      />
    {:else}
      <span class="truncate">{name}</span>
    {/if}
    {#if trigger && kind !== "comment"}
      {@const { enabled, initiallyOn } = trigger}
      <span class="ml-auto flex shrink-0 gap-1">
        {@render tool(
          nameWithKey(editor, t("triggers.enabled"), "enableTrigger"),
          Power,
          () => editor.setOptions(id, { enabled: !enabled }),
          enabled,
        )}
        {#if kind !== "script"}
          {@render tool(
            nameWithKey(editor, t("triggers.initiallyOn"), "initiallyOn"),
            Play,
            () => editor.setOptions(id, { initiallyOn: !initiallyOn }),
            initiallyOn,
          )}
        {/if}
        {#if isScript(card)}
          {@render tool(t("triggers.openScript"), SquareArrowOutUpRight, open)}
        {/if}
      </span>
    {/if}
  </div>

  {#if folded}
    <!-- Its title bar is all there is of it. -->
  {:else if kind === "category"}
    <p class="m-0 px-2 py-1.5 text-muted">
      {tCount("triggers.count", card.count)} · {t("triggers.openCategory")}
    </p>
  {:else if kind === "variable"}
    <button
      type="button"
      class="block w-full px-2 py-1.5 text-left text-normal enabled:hover:bg-hover"
      disabled={readOnly}
      onclick={() => {
        editor.select(id);
        editor.askValue();
      }}
    >
      {variableText}
    </button>
  {:else if trigger}
    {#if kind === "comment" || trigger.description || commenting}
      <div class="px-[7px] pt-[7px]" class:pb-[7px]={kind === "comment"}>
        <CommentBox
          value={trigger.description}
          disabled={readOnly}
          focus={commenting && !trigger.description}
          class={kind === "comment" ? "min-h-[3lh] max-h-[16lh]" : "max-h-[6lh]"}
          onsend={(description) => editor.setOptions(id, { description })}
        />
      </div>
    {/if}
    {#if isScript(card)}
      <div class="p-[7px]">
        <ScriptBox
          value={trigger.code ?? ""}
          language={editor.tree?.language ?? "jass"}
          {readOnly}
          class="min-h-[54px] text-small [&_.cm-editor]:max-h-[262px]"
          onsend={(code) => editor.setCode(id, code)}
        />
      </div>
    {:else if kind === "trigger"}
      <div class="pb-[7px]">
        {@render list(trigger, t("triggers.events"), "event", trigger.events)}
        {@render list(trigger, t("triggers.conditions"), "condition", trigger.conditions)}
        {@render list(trigger, t("triggers.actions"), "action", trigger.actions)}
      </div>
    {/if}
  {/if}
</div>
