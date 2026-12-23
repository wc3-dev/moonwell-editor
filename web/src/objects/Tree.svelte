<script lang="ts">
/**
 * A kind's tree with its filter. It can hold thousands of objects, so only the rows in view are drawn. Every row has the
 * same height, so the row at a scroll position is a division away.
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import { tick, untrack } from "svelte";
import type { Kind, TreeEntry } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import {
  customKey,
  groupKeys,
  iconOf,
  nextObject,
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
  filter: string;
  onpick: (id: string) => void;
};

let { kind, entries, problem, selected, filter = $bindable(), onpick }: Props = $props();

const rowHeight = 22;
const beyond = 12;

// Groups the user opened or closed. Of the others only Custom and Standard are open.
let toggled = $state<Record<string, boolean>>({});
let scroller: HTMLDivElement | undefined = $state();
let scrollTop = $state(0);
let height = $state(0);

function isOpen(key: string): boolean {
  return toggled[key] ?? (key === customKey(kind) || key === standardKey(kind));
}

const lines = $derived(entries ? treeLines(entries, kind, filter, isOpen) : []);
const first = $derived(Math.max(0, Math.floor(scrollTop / rowHeight) - beyond));
const last = $derived(Math.ceil((scrollTop + height) / rowHeight) + beyond);
const visible = $derived(lines.slice(first, last));

function toggle(key: string): void {
  toggled[key] = !isOpen(key);
  focusTree();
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
  const at = lines.findIndex((line) => line.type === "entry" && line.entry.id === entry.id);
  if (at < 0 || !scroller) return;
  const top = at * rowHeight;
  if (top < scroller.scrollTop || top + rowHeight > scroller.scrollTop + scroller.clientHeight) {
    scroller.scrollTop = Math.max(0, top - scroller.clientHeight / 2);
  }
}

// The keys go to the scroller and never to a row: a row scrolled out of view is taken out of the page, and the focus with
// it.
function focusTree(): void {
  scroller?.focus({ preventScroll: true });
}

function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "ArrowDown" && event.key !== "ArrowUp") return;
  event.preventDefault();
  const next = nextObject(lines, selected, event.key === "ArrowDown" ? 1 : -1);
  if (next) onpick(next);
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

  <div
    class="min-h-0 flex-1 overflow-auto outline-none"
    role="tree"
    aria-label={t("kind.unit")}
    tabindex="0"
    bind:this={scroller}
    bind:clientHeight={height}
    onscroll={() => (scrollTop = scroller?.scrollTop ?? 0)}
    {onkeydown}
  >
    <div class="relative" style:height="{lines.length * rowHeight}px">
      <div class="absolute inset-x-0 top-0" style:transform="translateY({first * rowHeight}px)">
        {#each visible as line (line.key)}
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
          {:else}
            {@const { entry } = line}
            {@const icon = iconOf(entry)}
            <button
              type="button"
              role="treeitem"
              tabindex="-1"
              aria-selected={entry.id === selected}
              class="flex w-full items-center gap-1.5 pr-2.5 text-left whitespace-nowrap {entry.id === selected
                ? 'bg-selection text-normal [&_*]:text-inherit'
                : 'hover:bg-hover'}"
              style:height="{rowHeight}px"
              style:padding-left="{28 + line.depth * 16}px"
              onclick={() => {
                focusTree();
                onpick(entry.id);
              }}
            >
              <!-- As World Editor shows one beside each object (mdlsvensson, 2026-10-27). The frame covers the border the game's
                   icons have (mdlsvensson, 2026-10-29). -->
              {#if icon}
                <span class="relative size-4 shrink-0">
                  <img
                    src={icon}
                    alt=""
                    class="block size-full rounded-[2px]"
                    loading="lazy"
                    draggable="false"
                    onerror={(event) => ((event.currentTarget as HTMLImageElement).style.visibility = "hidden")}
                  />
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
        {/each}
      </div>
    </div>
  </div>
</div>
