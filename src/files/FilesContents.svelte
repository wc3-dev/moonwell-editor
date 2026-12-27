<script lang="ts">
/**
 * The contents of the files' page: the folders of the map's files. A click shows what is in one. Files dropped on a folder go
 * into it, from outside the editor and from the table.
 */
import Files from "@lucide/svelte/icons/files";
import Folder from "@lucide/svelte/icons/folder";
import {
  FoldArrow,
  LongList,
  type MenuPlace,
  type OpenMenu,
  PopMenu,
  RenameInput,
  t,
} from "../controls/index.ts";
import { hasFiles, hasOwn } from "./dropped.ts";
import type { FilesEditor } from "./editor.svelte.ts";
import { folderMenu } from "./menus.ts";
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
    count: editor.table.files?.length ?? 0,
    open: null,
  },
  ...editor.table.folders,
]);
const shown = $derived(editor.table.folder.toLowerCase());
const { renaming } = $derived(editor.moving);
const renamed = $derived(renaming && "folder" in renaming ? renaming.folder : null);

let list: LongList<FolderLine> | undefined = $state();
let menu = $state.raw<OpenMenu | null>(null);
/** The folder that something is dragged over; null for none. */
let over = $state<string | null>(null);

function open(line: FolderLine): void {
  list?.focus();
  if (line.key !== shown) editor.table.openFolder(line.path);
}

function openMenu(line: FolderLine, at: MenuPlace): void {
  open(line);
  menu = { items: folderMenu(editor, line.path), at };
}

function onkeydown(event: KeyboardEvent & { currentTarget: HTMLElement }): void {
  // Those in the box of a new name are not for the tree.
  if (event.target !== event.currentTarget || event.altKey || event.ctrlKey) return;
  const at = lines.findIndex(({ key }) => key === shown);
  const line = lines[at];
  const last = lines.length - 1;
  const to = { ArrowUp: at - 1, ArrowDown: at + 1, Home: 0, End: last }[event.key];
  if (to !== undefined) {
    const beside = lines[to];
    if (beside) {
      open(beside);
      list?.show(to);
    }
  } else if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
    if (line && line.open !== null && line.open !== (event.key === "ArrowRight"))
      editor.table.toggle(line);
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
  editor.table.problem === "" && (hasFiles(event) || (hasOwn(event) && key !== ""));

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
  if (hasFiles(event)) void editor.importing.drop(event.dataTransfer, line.path || undefined);
  else void editor.moving.into(line.path);
}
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
        ondblclick={() => line.open !== null && editor.table.toggle(line)}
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
        <FoldArrow
          open={line.open}
          onclick={() => {
            list?.focus();
            editor.table.toggle(line);
          }}
        />
        <span class="shrink-0 text-faint">
          {#if line.key === ""}<Files size={13} />{:else}<Folder size={13} />{/if}
        </span>
        {#if line.key !== "" && line.path === renamed}
          <RenameInput
            value={line.name}
            label={t("imports.newName", { name: line.name })}
            onname={(name) => editor.moving.renamed(name)}
            next={() => list}
          />
        {:else}
          <span class="truncate">{line.name}</span>
        {/if}
        <span class="ml-auto font-mono text-mono text-faint">{line.count}</span>
      </div>
    {/snippet}
  </LongList>
</aside>

<PopMenu label={t("imports.folders")} bind:menu />
