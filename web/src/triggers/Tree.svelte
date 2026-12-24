<script lang="ts">
/** The map's categories with what is in them, in World Editor's order, and the buttons that make more. */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import type { TreeItem } from "../bridge/index.ts";
import { IconButton, nameWithKey, renameBox, t } from "../controls/index.ts";
import { isScript, nameOf } from "../scripts/index.ts";
import { TreeDrag } from "./drag.svelte.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { itemIcons } from "./looks.ts";
import { itemMenu, newItems } from "./menus.ts";

let { editor }: { editor: TriggerEditor } = $props();

const { here, rows, readOnly } = $derived(editor);
const drag = $derived(new TreeDrag(editor));
let tree: HTMLDivElement | undefined = $state();

/** The keys go to the tree and never to a row, which goes when its category closes, and the focus with it. */
function focusTree(): void {
  tree?.focus({ preventScroll: true });
}

function pick(item: TreeItem): void {
  focusTree();
  editor.select(item.id, true);
}

function openMenu(item: TreeItem, x: number, y: number): void {
  focusTree();
  editor.select(item.id);
  here.menu = { items: itemMenu(editor, item), at: { x, y } };
}

const beside: Record<string, number> = { ArrowUp: -1, ArrowDown: 1 };

function onkeydown(event: KeyboardEvent): void {
  if (event.target !== tree) return;
  const at = rows.findIndex(({ item }) => item === editor.item);
  const step = beside[event.key];
  const row = rows[at];
  if (step !== undefined) {
    const next = rows[at < 0 ? 0 : at + step];
    if (next) editor.select(next.item.id, true);
  } else if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
    const opens = event.key === "ArrowRight";
    if (row?.children && editor.isOpen(row.item) !== opens) editor.toggle(row.item);
  } else {
    return;
  }
  event.preventDefault();
}

/** The key for a menu goes to the tree too, and opens the menu of what is selected at its row. */
function menuByKey(event: MouseEvent): void {
  const { item } = editor;
  if (event.button === 2 || event.target !== tree || !item) return;
  event.preventDefault();
  const row = tree?.querySelector('[aria-selected="true"]')?.getBoundingClientRect();
  if (row) openMenu(item, row.left + 28, row.bottom);
}

/** What is selected, here or on the grid, is in view. */
function reveal(row: HTMLElement): void {
  row.scrollIntoView({ block: "nearest" });
}

function lookOf(item: TreeItem): string {
  const takes = drag.at?.id === item.id ? drag.at.place : null;
  if (takes === "inside") {
    return "bg-accent-background text-normal outline-1 -outline-offset-1 outline-accent";
  }
  const line = {
    before: "shadow-[inset_0_2px_0_var(--accent-normal)]",
    after: "shadow-[inset_0_-2px_0_var(--accent-normal)]",
  };
  if (takes) return `text-soft ${line[takes]}`;
  if (item !== editor.item) return "text-soft hover:bg-hover";
  return here.zone === "tree"
    ? "bg-selection text-normal [&_*]:text-inherit"
    : "bg-raised text-normal";
}
</script>

<aside
  class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel"
  aria-label={t("triggers.tree")}
  onpointerdown={() => (here.zone = "tree")}
  onfocusin={() => (here.zone = "tree")}
>
  <div class="flex items-center gap-0.5 px-[3px] py-px">
    {#each newItems as { kind, name, icon, command } (kind)}
      <IconButton
        {name}
        title={command && nameWithKey(editor, name, command)}
        {icon}
        size={16}
        class="rounded-ui p-1.5"
        disabled={readOnly}
        onclick={() => void editor.add(kind)}
      />
    {/each}
  </div>
  <div class="px-[3px] pb-[3px]">
    <input
      class="w-full rounded-ui border border-transparent bg-field px-2 py-px text-normal outline-none focus:border-accent"
      placeholder={t("triggers.filter")}
      aria-label={t("triggers.filter")}
      bind:value={here.filter}
      onkeydown={(event) => {
        if (event.key !== "Escape" || !here.filter) return;
        event.stopPropagation();
        here.filter = "";
      }}
    />
  </div>
  <div
    class="min-h-0 flex-1 overflow-auto py-1 outline-none"
    role="tree"
    aria-label={t("triggers.tree")}
    tabindex="0"
    bind:this={tree}
    {onkeydown}
    oncontextmenu={menuByKey}
  >
    {#each rows as { item, depth, children } (item.id)}
      {@const Icon = itemIcons[item.kind]}
      {@const selected = item === editor.item}
      {@const renaming = here.renaming?.id === item.id && here.renaming.zone === "tree"}
      {@const faint = item.enabled ? "" : "text-faint"}
      <!-- svelte-ignore a11y_click_events_have_key_events (the tree has the keys) -->
      <div
        class="flex h-[22px] items-center gap-1 pr-2 {lookOf(item)}"
        style:padding-left="{depth * 16 + 4}px"
        role="treeitem"
        aria-level={depth + 1}
        aria-selected={selected}
        aria-expanded={children ? editor.isOpen(item) : undefined}
        tabindex="-1"
        draggable={!readOnly && item.kind !== "root" && !renaming}
        onclick={() => pick(item)}
        ondblclick={() => isScript(item) && !renaming && editor.openScript(item.id)}
        oncontextmenu={(event) => {
          event.preventDefault();
          openMenu(item, event.clientX, event.clientY);
        }}
        ondragstart={(event) => drag.start(event, item)}
        ondragover={(event) => drag.over(event, item)}
        ondragleave={drag.left}
        ondrop={(event) => drag.drop(event, item)}
        ondragend={drag.end}
        {@attach selected && reveal}
      >
        {#if children && item.kind !== "root"}
          <button
            type="button"
            class="shrink-0 text-muted hover:text-normal"
            tabindex="-1"
            aria-label={editor.isOpen(item)
              ? t("triggers.close", { name: item.name })
              : t("triggers.open", { name: item.name })}
            onclick={(event) => {
              event.stopPropagation();
              focusTree();
              editor.toggle(item);
            }}
          >
            {#if editor.isOpen(item)}<ChevronDown size={14} />{:else}<ChevronRight size={14} />{/if}
          </button>
        {:else}
          <span class="w-[14px] shrink-0"></span>
        {/if}
        <Icon size={15} class="shrink-0 {faint || 'text-muted'}" />
        {#if renaming}
          <input
            class="min-w-0 flex-1 rounded-ui border border-accent bg-field px-1 py-0 text-normal outline-none"
            value={item.name}
            aria-label={t("triggers.name")}
            spellcheck="false"
            onclick={(event) => event.stopPropagation()}
            {@attach renameBox(
              (name) => editor.renamed(item.id, name),
              () => tree,
            )}
          />
        {:else}
          <span class="truncate {faint}">{nameOf(item)}</span>
        {/if}
      </div>
    {/each}
  </div>
</aside>
