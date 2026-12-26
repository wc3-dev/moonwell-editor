<script lang="ts">
/** The stage of the files' page: the files of the folder open as a table, which takes files and folders dropped on it. */
import ArrowDown from "@lucide/svelte/icons/arrow-down";
import ArrowUp from "@lucide/svelte/icons/arrow-up";
import { untrack } from "svelte";
import type { ImportedFile } from "../bridge/index.ts";
import {
  LongList,
  Menu,
  type MenuItem,
  type MenuPlace,
  renameBox,
  t,
  tCount,
} from "../controls/index.ts";
import { carry, hasFiles } from "./dropped.ts";
import type { FilesEditor } from "./editor.svelte.ts";
import FileMark from "./FileMark.svelte";
import {
  type Column,
  fileOf,
  folderOf,
  kindNames,
  languageName,
  modeNames,
  sizeOf,
  sizeText,
} from "./table.ts";

let { editor }: { editor: FilesEditor } = $props();

const rowHeight = 24;
const columns: { of: Column; name: string }[] = [
  { of: "name", name: t("imports.column.name") },
  { of: "folder", name: t("imports.column.folder") },
  { of: "kind", name: t("imports.column.kind") },
  { of: "mode", name: t("imports.column.mode") },
  { of: "teen", name: t("imports.column.teen") },
  { of: "locale", name: t("imports.column.locale") },
  { of: "size", name: t("imports.column.size") },
];
const grid =
  "grid grid-cols-[minmax(140px,3fr)_minmax(80px,2fr)_72px_104px_40px_minmax(56px,1fr)_64px] items-center gap-x-2 px-2 whitespace-nowrap";

const { chosen, files, rows } = $derived(editor);
const renamed = $derived(
  editor.renaming && "file" in editor.renaming ? editor.renaming.file : null,
);
const total = $derived(
  chosen.length > 0
    ? tCount("imports.chosen", chosen.length, { of: rows.length, size: sizeText(sizeOf(chosen)) })
    : tCount("imports.count", rows.length, { size: sizeText(sizeOf(rows)) }),
);

let list: LongList<ImportedFile> | undefined = $state();
let menu = $state.raw<{ items: MenuItem[]; at: MenuPlace } | null>(null);
/** Whether files from outside are dragged over it. */
let over = $state(false);

// What is chosen comes into view, such as what was just brought in.
$effect(() => {
  if (editor.at >= 0) list?.show(editor.at);
});

function pick(file: ImportedFile, held?: { ctrlKey: boolean; shiftKey: boolean }): void {
  list?.focus();
  editor.pick(file, held);
}

function openMenu(file: ImportedFile, at: MenuPlace): void {
  if (!editor.isChosen(file)) pick(file);
  list?.focus();
  menu = { items: editor.menu(), at };
}

/** The key for a menu opens the one of what is chosen. */
function menuByKey(event: MouseEvent & { currentTarget: HTMLElement }): void {
  if (event.button === 2 || event.target !== event.currentTarget || chosen.length === 0) return;
  event.preventDefault();
  const row = event.currentTarget.querySelector('[aria-selected="true"]')?.getBoundingClientRect();
  menu = {
    items: editor.menu(),
    at: row ? { x: row.left + 28, y: row.bottom } : { x: event.clientX, y: event.clientY },
  };
}

function onkeydown(event: KeyboardEvent & { currentTarget: HTMLElement }): void {
  // Those in the box of a new name are not for the table.
  if (event.target !== event.currentTarget) return;
  if (event.key === "Escape") {
    if (chosen.length === 0) return;
    event.stopPropagation();
    editor.chooseNone();
    return;
  }
  const page = Math.max(1, Math.floor(event.currentTarget.clientHeight / rowHeight) - 1);
  const by = {
    ArrowUp: -1,
    ArrowDown: 1,
    PageUp: -page,
    PageDown: page,
    Home: -rows.length,
    End: rows.length,
  }[event.key];
  if (by === undefined || event.ctrlKey || event.altKey) return;
  event.preventDefault();
  const next = editor.step(by, event.shiftKey);
  if (next >= 0) list?.show(next);
}

function drag(event: DragEvent, file: ImportedFile): void {
  if (!editor.isChosen(file)) editor.pick(file);
  carry(event, editor.chosen);
}

function dragOver(event: DragEvent): void {
  if (!hasFiles(event) || editor.problem) return;
  event.preventDefault();
  if (event.dataTransfer) event.dataTransfer.dropEffect = "copy";
  over = true;
}

function dragLeave(event: DragEvent & { currentTarget: HTMLElement }): void {
  const to = event.relatedTarget;
  if (!(to instanceof Node && event.currentTarget.contains(to))) over = false;
}

function drop(event: DragEvent): void {
  over = false;
  if (!hasFiles(event) || !event.dataTransfer || editor.problem) return;
  event.preventDefault();
  void editor.drop(event.dataTransfer);
}

const nameBox = () =>
  renameBox(
    (name) => editor.renamed(name),
    () => list,
  );
</script>

<section
  class="relative flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui bg-panel"
  aria-label={t("imports.table")}
  ondragover={dragOver}
  ondragleave={dragLeave}
  ondrop={drop}
>
  <div class="overflow-hidden border-b border-line [scrollbar-gutter:stable]">
    <div class="{grid} h-6" role="group" aria-label={t("imports.sort")}>
      {#each columns as { of, name } (of)}
        {@const on = editor.order.by === of}
        <button
          type="button"
          class="flex min-w-0 items-center gap-1 text-left hover:text-normal {on
            ? 'text-normal'
            : 'text-muted'} {of === 'size' ? 'justify-end' : ''}"
          title={t("imports.sortBy", { column: name })}
          aria-pressed={on}
          onclick={() => editor.sortBy(of)}
        >
          <span class="truncate">{name}</span>
          {#if on}
            <span class="shrink-0 text-faint">
              {#if editor.order.down}<ArrowDown size={11} />{:else}<ArrowUp size={11} />{/if}
            </span>
          {/if}
        </button>
      {/each}
    </div>
  </div>

  {#if editor.problem}
    <p class="m-0 px-2.5 py-1 text-warning" role="alert">{editor.problem}</p>
  {/if}
  {#if !files && !editor.problem}
    <p class="m-0 px-2.5 py-1 text-muted">{t("imports.loading")}</p>
  {:else if files?.length === 0}
    <p class="m-0 px-2.5 py-1 text-muted">{t("imports.none")}</p>
  {:else if files && rows.length === 0}
    <p class="m-0 px-2.5 py-1 text-muted">{t("imports.noMatch")}</p>
  {/if}

  <LongList
    label={t("imports.table")}
    role="listbox"
    items={rows}
    keyOf={({ path }) => path}
    {rowHeight}
    class="min-h-0 flex-1 [scrollbar-gutter:stable]"
    bind:this={list}
    {onkeydown}
    oncontextmenu={menuByKey}
  >
    {#snippet row(file)}
      {@const on = editor.isChosen(file)}
      {@const name = fileOf(file.name)}
      <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
      <div
        class="{grid} {on ? 'bg-selection text-normal' : 'hover:bg-hover'}"
        style:height="{rowHeight}px"
        role="option"
        aria-selected={on}
        tabindex="-1"
        title={file.path}
        draggable={file.path !== renamed && !editor.problem}
        onclick={(event) => pick(file, event)}
        ondblclick={() => !editor.problem && editor.rename()}
        oncontextmenu={(event) => {
          event.preventDefault();
          openMenu(file, { x: event.clientX, y: event.clientY });
        }}
        ondragstart={(event) => drag(event, file)}
      >
        <span class="flex min-w-0 items-center gap-1.5">
          <FileMark {file} />
          {#if file.path === renamed}
            <input
              class="min-w-0 flex-1 rounded-ui border border-accent bg-field px-1 py-0 text-normal outline-none"
              value={name}
              aria-label={t("imports.newName", { name })}
              spellcheck="false"
              onclick={(event) => event.stopPropagation()}
              ondblclick={(event) => event.stopPropagation()}
              {@attach untrack(() => nameBox())}
            />
          {:else}
            <span class="truncate text-normal">{name}</span>
          {/if}
        </span>
        <span class="truncate text-muted">{folderOf(file.name)}</span>
        <span class="truncate">{kindNames[file.kind]}</span>
        <span class="truncate">{file.mode === "any" ? "" : modeNames[file.mode]}</span>
        <span class="truncate">{file.teen ? t("imports.yes") : ""}</span>
        <span class="truncate" title={file.locale ? languageName(file.locale) : undefined}>{file.locale}</span>
        {#if file.size === null}
          <span class="truncate text-right text-warning" title={t("imports.missing")}>{t("imports.missingShort")}</span>
        {:else}
          <span class="truncate text-right font-mono text-mono">{sizeText(file.size)}</span>
        {/if}
      </div>
    {/snippet}
  </LongList>

  <p class="m-0 flex h-5 shrink-0 items-center border-t border-line px-2 text-small text-faint" role="status">
    {editor.busy || (files ? total : "")}
  </p>
  {#if over}
    <div class="pointer-events-none absolute inset-0 rounded-ui border-2 border-accent"></div>
  {/if}
</section>

{#if menu}
  {#key menu}
    <Menu label={t("imports.table")} items={menu.items} at={menu.at} onclose={() => (menu = null)} />
  {/key}
{/if}
