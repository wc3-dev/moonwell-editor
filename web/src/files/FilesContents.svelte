<script lang="ts">
/**
 * The contents of the files' page: the folders of the map's files. A click shows what is in one. Files dropped on a folder go
 * into it, from outside the editor and from the table.
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import Files from "@lucide/svelte/icons/files";
import Folder from "@lucide/svelte/icons/folder";
import { untrack } from "svelte";
import { LongList, Menu, type MenuItem, type MenuPlace, renameBox, t } from "../controls/index.ts";
import { hasFiles, hasOwn } from "./dropped.ts";
import type { FilesEditor } from "./editor.svelte.ts";
import type { FolderLine } from "./table.ts";

let { editor }: { editor: FilesEditor } = $props();

const rowHeight = 22;

/** Every file, and then the folders. */
const lines = $derived<FolderLine[]>([
  {
    key: "",
    path: "",
    name: t("imports.all"),
    depth: 0,
    count: editor.files?.length ?? 0,
    open: null,
  },
  ...editor.folders,
]);
const shown = $derived(editor.folder.toLowerCase());
const renamed = $derived(
  editor.renaming && "folder" in editor.renaming ? editor.renaming.folder : null,
);

let list: LongList<FolderLine> | undefined = $state();
let menu = $state.raw<{ items: MenuItem[]; at: MenuPlace } | null>(null);
/** The folder that something is dragged over; null for none. */
let over = $state<string | null>(null);

function open(line: FolderLine): void {
  list?.focus();
  if (line.key !== shown) editor.openFolder(line.path);
}

function openMenu(line: FolderLine, at: MenuPlace): void {
  open(line);
  menu = { items: editor.folderMenu(line.path), at };
}

function onkeydown(event: KeyboardEvent & { currentTarget: HTMLElement }): void {
  // Those in the box of a new name are not for the tree.
  if (event.target !== event.currentTarget) return;
  const at = lines.findIndex(({ key }) => key === shown);
  const line = lines[at];
  const step = { ArrowUp: -1, ArrowDown: 1 }[event.key];
  if (step !== undefined) {
    const beside = lines[at + step];
    if (beside) {
      open(beside);
      list?.show(at + step);
    }
  } else if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
    if (line && line.open !== null && line.open !== (event.key === "ArrowRight"))
      editor.toggle(line);
  } else {
    return;
  }
  event.preventDefault();
}

/** The key for a menu opens the one of the folder that shows. */
function menuByKey(event: MouseEvent & { currentTarget: HTMLElement }): void {
  if (event.button === 2 || event.target !== event.currentTarget) return;
  event.preventDefault();
  const line = lines.find(({ key }) => key === shown);
  const row = event.currentTarget.querySelector('[aria-selected="true"]')?.getBoundingClientRect();
  if (line && row) openMenu(line, { x: row.left + 28, y: row.bottom });
}

/** Whether what is dragged can be dropped on a folder. The map's own files are somewhere already, so not on every file. */
const takes = (event: DragEvent, { key }: FolderLine): boolean =>
  editor.problem === "" && (hasFiles(event) || (hasOwn(event) && key !== ""));

function dragOver(event: DragEvent, line: FolderLine): void {
  if (!takes(event, line)) return;
  event.preventDefault();
  event.stopPropagation();
  if (event.dataTransfer) event.dataTransfer.dropEffect = hasFiles(event) ? "copy" : "move";
  over = line.key;
}

function drop(event: DragEvent, line: FolderLine): void {
  over = null;
  if (!takes(event, line) || !event.dataTransfer) return;
  event.preventDefault();
  event.stopPropagation();
  if (hasFiles(event)) void editor.drop(event.dataTransfer, line.path || undefined);
  else void editor.moveInto(line.path);
}

const nameBox = () =>
  renameBox(
    (name) => editor.renamed(name),
    () => list,
  );
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel pt-[3px]" aria-label={t("imports.folders")}>
  <LongList
    label={t("imports.folders")}
    role="tree"
    items={lines}
    keyOf={({ key }) => key}
    {rowHeight}
    bind:this={list}
    {onkeydown}
    oncontextmenu={menuByKey}
  >
    {#snippet row(line)}
      {@const on = line.key === shown}
      <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
      <div
        class="flex items-center gap-1.5 pr-2.5 whitespace-nowrap {on
          ? 'bg-selection text-normal'
          : 'hover:bg-hover'} {over === line.key ? 'outline -outline-offset-1 outline-accent' : ''}"
        style:height="{rowHeight}px"
        style:padding-left="{4 + line.depth * 14}px"
        role="treeitem"
        aria-level={line.depth + 1}
        aria-selected={on}
        aria-expanded={line.open ?? undefined}
        tabindex="-1"
        title={line.path}
        onclick={() => open(line)}
        ondblclick={() => line.open !== null && editor.toggle(line)}
        oncontextmenu={(event) => {
          event.preventDefault();
          openMenu(line, { x: event.clientX, y: event.clientY });
        }}
        ondragover={(event) => dragOver(event, line)}
        ondragleave={() => {
          if (over === line.key) over = null;
        }}
        ondrop={(event) => drop(event, line)}
      >
        {#if line.open !== null}
          <button
            type="button"
            class="shrink-0 text-faint hover:text-normal"
            tabindex="-1"
            aria-hidden="true"
            onclick={(event) => {
              event.stopPropagation();
              list?.focus();
              editor.toggle(line);
            }}
            ondblclick={(event) => event.stopPropagation()}
          >
            {#if line.open}<ChevronDown size={13} />{:else}<ChevronRight size={13} />{/if}
          </button>
        {:else}
          <span class="w-[13px] shrink-0"></span>
        {/if}
        <span class="shrink-0 text-faint">
          {#if line.key === ""}<Files size={13} />{:else}<Folder size={13} />{/if}
        </span>
        {#if line.key !== "" && line.path === renamed}
          <input
            class="min-w-0 flex-1 rounded-ui border border-accent bg-field px-1 py-0 text-normal outline-none"
            value={line.name}
            aria-label={t("imports.newName", { name: line.name })}
            spellcheck="false"
            onclick={(event) => event.stopPropagation()}
            ondblclick={(event) => event.stopPropagation()}
            {@attach untrack(() => nameBox())}
          />
        {:else}
          <span class="truncate">{line.name}</span>
        {/if}
        <span class="ml-auto font-mono text-mono text-faint">{line.count}</span>
      </div>
    {/snippet}
  </LongList>
</aside>

{#if menu}
  {#key menu}
    <Menu label={t("imports.folders")} items={menu.items} at={menu.at} onclose={() => (menu = null)} />
  {/key}
{/if}
