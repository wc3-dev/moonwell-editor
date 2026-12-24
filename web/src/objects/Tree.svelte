<script lang="ts">
/** A kind's tree with its filter. */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import { tick, untrack } from "svelte";
import type { Kind, TreeEntry } from "../bridge/index.ts";
import { LongList, type MenuPlace, t } from "../controls/index.ts";
import {
  customKey,
  groupKeys,
  iconPath,
  kindLooks,
  type Line,
  nextObject,
  Picture,
  standardKey,
  treeLines,
} from "../lists/index.ts";

type Props = {
  kind: Kind;
  /** The kind's objects; null while they load. */
  entries: TreeEntry[] | null;
  /** Why they could not be read; "" when they could. */
  problem: string;
  selected: string | null;
  /**
   * Whether the user is in the tree, where a copy takes its object: elsewhere it only shows faintly which one is open
   * (mdlsvensson, 2026-10-27).
   */
  active: boolean;
  /** The object whose name is in a box to change (mdlsvensson, 2026-10-29); null for none. */
  renaming: string | null;
  filter: string;
  onpick: (id: string) => void;
  /** An object's menu is asked for. */
  onmenu: (id: string, at: MenuPlace) => void;
  /** A name was typed for the object renamed; null when the user gave it up. */
  onrename: (id: string, name: string | null) => void;
};

let {
  kind,
  entries,
  problem,
  selected,
  active,
  renaming,
  filter = $bindable(),
  onpick,
  onmenu,
  onrename,
}: Props = $props();

const rowHeight = 22;

// Groups the user opened or closed. Of the others only Custom and Standard are open.
let toggled = $state<Record<string, boolean>>({});
let list: LongList<Line> | undefined = $state();

function isOpen(key: string): boolean {
  return toggled[key] ?? (key === customKey(kind) || key === standardKey(kind));
}

const lines = $derived(entries ? treeLines(entries, kind, filter, isOpen) : []);

function toggle(key: string): void {
  toggled[key] = !isOpen(key);
  list?.focus();
}

// Opens the groups of an object picked elsewhere and scrolls it into view. Only once: a group the user closes afterwards
// stays closed, and a tree read again after an edit leaves the scroll alone.
let revealed = "";
$effect(() => {
  const entry = entries?.find((each) => each.id === selected);
  if (entry) untrack(() => reveal(entry));
});

async function reveal(entry: TreeEntry): Promise<void> {
  if (revealed === `${kind}:${entry.id}`) return;
  revealed = `${kind}:${entry.id}`;
  for (const key of groupKeys(kind, entry)) {
    if (!isOpen(key)) toggled[key] = true;
  }
  await tick();
  list?.show(lines.findIndex((line) => line.type === "entry" && line.entry.id === entry.id));
}

function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return;
  event.preventDefault();
  const next = nextObject(lines, selected, event.key === "ArrowDown" ? 1 : -1);
  if (next) onpick(next);
}

/** The key for a menu goes to the list, which has the focus, and opens the menu of the object selected at its row. */
function menuByKey(event: MouseEvent & { currentTarget: HTMLElement }): void {
  const { currentTarget: tree } = event;
  if (event.button === 2 || event.target !== tree || selected === null) return;
  event.preventDefault();
  const row = tree.querySelector('[aria-selected="true"]')?.getBoundingClientRect();
  onmenu(
    selected,
    row ? { x: row.left + 28, y: row.bottom } : { x: event.clientX, y: event.clientY },
  );
}

/** The box of a new name: it has the cursor with the name selected, and is left once. */
function renameBox(id: string) {
  return (box: HTMLInputElement) => {
    box.focus();
    box.select();
    let left = false;
    const leave = (name: string | null) => {
      if (left) return;
      left = true;
      onrename(id, name);
    };
    const key = (event: KeyboardEvent) => {
      event.stopPropagation();
      if (event.isComposing || !["Enter", "Escape"].includes(event.key)) return;
      event.preventDefault();
      leave(event.key === "Enter" ? box.value : null);
      list?.focus();
    };
    const blur = () => leave(box.value);
    box.addEventListener("keydown", key);
    box.addEventListener("blur", blur);
    return () => {
      box.removeEventListener("keydown", key);
      box.removeEventListener("blur", blur);
    };
  };
}

function clearOnEscape(event: KeyboardEvent): void {
  if (event.key === "Escape" && filter) {
    event.stopPropagation();
    filter = "";
  }
}
</script>

<div class="flex h-full min-h-0 flex-col">
  <div class="p-[3px]">
    <input
      class="w-full rounded-ui border border-transparent bg-field px-2 py-px text-normal outline-none focus:border-accent"
      placeholder={t("tree.filterPlaceholder")}
      aria-label={t("tree.filter")}
      bind:value={filter}
      onkeydown={clearOnEscape}
    />
  </div>

  {#if problem}
    <p class="m-0 px-2.5 text-warning">{problem}</p>
  {:else if !entries}
    <p class="m-0 px-2.5 text-muted">{t("tree.loading")}</p>
  {:else if lines.length === 0}
    <p class="m-0 px-2.5 text-muted">{t("tree.noMatch", { filter })}</p>
  {/if}

  <LongList
    label={kindLooks[kind].name}
    role="tree"
    items={lines}
    keyOf={({ key }) => key}
    {rowHeight}
    bind:this={list}
    {onkeydown}
    oncontextmenu={menuByKey}
  >
    {#snippet row(line)}
      {#if line.type === "group"}
        <!-- The headings have no arrow of their own: their text is level with the arrows of what they hold (mdlsvensson,
             2026-11-01). -->
        <button
          type="button"
          class="flex w-full items-center gap-1.5 pr-2.5 text-left whitespace-nowrap {line.depth < 0
            ? 'font-semibold hover:text-normal'
            : 'hover:bg-hover'}"
          style:height="{rowHeight}px"
          style:padding-left="{line.depth < 0 ? 14 : 10 + line.depth * 16}px"
          aria-expanded={line.open}
          onclick={() => toggle(line.key)}
        >
          {#if line.depth >= 0}
            <span class="flex w-3 shrink-0 text-faint">
              {#if line.open}<ChevronDown size={12} />{:else}<ChevronRight size={12} />{/if}
            </span>
          {/if}
          {line.name}
          <span class="ml-auto font-mono text-mono font-normal text-faint">{line.count}</span>
        </button>
      {:else if line.entry.id === renaming}
        <div
          class="flex w-full items-center gap-1.5 bg-selection pr-2.5"
          style:height="{rowHeight}px"
          style:padding-left="{28 + line.depth * 16}px"
        >
          <input
            class="min-w-0 flex-1 rounded-ui border border-accent bg-field px-1 py-0 text-normal outline-none"
            value={line.entry.name}
            aria-label={t("tree.newName", { id: line.entry.id })}
            spellcheck="false"
            {@attach untrack(() => renameBox(line.entry.id))}
          />
          <span class="pl-2 font-mono text-mono text-faint">{line.entry.id}</span>
        </div>
      {:else}
        {@const { entry } = line}
        {@const icon = iconPath(entry)}
        <button
          type="button"
          role="treeitem"
          tabindex="-1"
          aria-selected={entry.id === selected}
          class="flex w-full items-center gap-1.5 pr-2.5 text-left whitespace-nowrap {entry.id !== selected
            ? 'hover:bg-hover'
            : active
              ? 'bg-selection text-normal [&_*]:text-inherit'
              : 'bg-raised text-normal'}"
          style:height="{rowHeight}px"
          style:padding-left="{28 + line.depth * 16}px"
          onclick={() => {
            list?.focus();
            onpick(entry.id);
          }}
          oncontextmenu={(event) => {
            event.preventDefault();
            list?.focus();
            onmenu(entry.id, { x: event.clientX, y: event.clientY });
          }}
        >
          <!-- As World Editor shows one beside each object (mdlsvensson, 2026-10-27). The frame covers the border the game's
               icons have (mdlsvensson, 2026-10-29). -->
          {#if icon}
            <span class="relative size-4 shrink-0">
              <Picture path={icon} class="size-full" />
              <span
                class="pointer-events-none absolute inset-0 rounded-[2px] shadow-[inset_0_0_0_1px_var(--text-faint)]"
              ></span>
            </span>
          {/if}
          <span class="truncate {entry.baseId === null ? '' : 'text-accent-text'}">
            {entry.name}
            {#if entry.suffix}<span class="text-muted">{entry.suffix}</span>{/if}
          </span>
          {#if entry.changed && entry.baseId === null}
            <span class="size-1.5 shrink-0 rounded-full bg-changed" title={t("tree.changed")}></span>
          {/if}
          <span class="ml-auto pl-2 font-mono text-mono text-faint">{entry.id}</span>
        </button>
      {/if}
    {/snippet}
  </LongList>
</div>
