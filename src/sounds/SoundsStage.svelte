<script lang="ts">
/**
 * The stage of the sound editor: the files that can become a sound, by their folders. A click chooses one, with Ctrl beside
 * what is chosen already and with Shift up to it, and a double click plays it.
 */
import AudioLines from "@lucide/svelte/icons/audio-lines";
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import Music from "@lucide/svelte/icons/music";
import { dialogOpen, LongList, Menu, type MenuPlace, t } from "../controls/index.ts";
import DeleteSounds from "./DeleteSounds.svelte";
import type { SoundEditor } from "./editor.svelte.ts";
import { type FileRow, plainOf, type Row, rowOf } from "./files.ts";
import { filesMenu } from "./menus.ts";

let { editor }: { editor: SoundEditor } = $props();

const { files, here, playing, used } = $derived(editor);
const { rows } = $derived(files);
const rowHeight = 22;
/** The files of the sounds chosen in the contents. */
const played = $derived(new Set(editor.sounds.map(({ path }) => plainOf(path))));
const Icon = $derived(here.source === "music" ? Music : AudioLines);

let list: LongList<Row> | undefined = $state();
let menu = $state.raw<MenuPlace | null>(null);
/** The row the arrow keys go on from; a folder can be one, which is not chosen by that. */
let at = $state("");

$effect(() => {
  if (!here.shows || !list || !rows) return;
  const row = rowOf(rows, here.shows);
  list.show(row);
  at = rows[row]?.path ?? here.shows;
  here.shows = "";
});
$effect(() => playing.follow());
// It stops with the page, and with the map.
$effect(() => {
  void here;
  return playing.player.stop;
});

const isChosen = (row: Row) => !row.folder && here.paths.includes(row.path);

function lookOf(row: Row): string {
  if (isChosen(row)) return "bg-selection text-normal";
  if (!row.folder && played.has(plainOf(row.path))) return "bg-raised text-normal";
  return "text-soft hover:bg-hover";
}

function pick(row: Row, event?: MouseEvent): void {
  list?.focus();
  at = row.path;
  if (row.folder) files.toggle(row.path);
  else files.pick(row.path, event);
}

function openMenu(row: FileRow, place: MenuPlace): void {
  if (!isChosen(row)) pick(row);
  list?.focus();
  menu = place;
}

function onkeydown(event: KeyboardEvent): void {
  if (!rows || event.altKey || event.ctrlKey) return;
  const index = rows.findIndex(({ path }) => path === at);
  const row = rows[index];
  const last = rows.length - 1;
  const to = { ArrowUp: index < 0 ? 0 : index - 1, ArrowDown: index + 1, Home: 0, End: last }[
    event.key
  ];
  if (to !== undefined) {
    const next = rows[to];
    if (next) {
      at = next.path;
      if (!next.folder) files.pick(next.path);
      list?.show(rows.indexOf(next));
    }
  } else if (event.key === "ArrowLeft" || event.key === "ArrowRight") {
    if (row?.folder && row.open !== (event.key === "ArrowRight")) files.toggle(row.path);
  } else {
    return;
  }
  event.preventDefault();
}

/** Esc works wherever the focus is, unless a box, a menu or a dialog has its own use for it. */
function onescape(event: KeyboardEvent): void {
  if (event.key !== "Escape" || event.defaultPrevented || dialogOpen()) return;
  event.preventDefault();
  editor.letGo();
}
</script>

<svelte:window onkeydown={onescape} />

<section class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel pt-1" aria-label={t("sounds.files")}>
  {#if files.problem}
    <p class="mx-2 my-1 text-warning">{files.problem}</p>
  {:else if !rows}
    <p class="mx-2 my-1 text-muted">{t("sounds.loading")}</p>
  {:else if rows.length === 0}
    <p class="mx-2 my-1 text-muted">
      {here.fileFilter ? t("tree.noMatch", { filter: here.fileFilter }) : t("sounds.noneImported")}
    </p>
  {/if}
  <LongList
    label={t("sounds.files")}
    role="tree"
    items={rows ?? []}
    keyOf={({ folder, path }) => (folder ? `${path}/` : path)}
    {rowHeight}
    bind:this={list}
    {onkeydown}
  >
    {#snippet row(row)}
      <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
      <div
        class="flex items-center gap-1.5 pr-2.5 whitespace-nowrap {lookOf(row)} {row.path === at
          ? 'outline-1 -outline-offset-1 outline-line'
          : ''}"
        style:height="{rowHeight}px"
        style:padding-left="{6 + row.depth * 14}px"
        role="treeitem"
        aria-level={row.depth + 1}
        aria-selected={isChosen(row)}
        aria-expanded={row.folder ? row.open : undefined}
        tabindex="-1"
        onclick={(event) => pick(row, event)}
        ondblclick={() => row.folder || playing.play()}
        oncontextmenu={(event) => {
          event.preventDefault();
          if (!row.folder) openMenu(row, { x: event.clientX, y: event.clientY });
        }}
      >
        {#if row.folder}
          <span class="shrink-0 text-faint">
            {#if row.open}<ChevronDown size={13} />{:else}<ChevronRight size={13} />{/if}
          </span>
          <span class="truncate">{row.name}</span>
          <span class="ml-auto font-mono text-mono text-faint">{row.count}</span>
        {:else}
          {@const inMap = used.has(plainOf(row.path))}
          <span class="shrink-0 {inMap ? 'text-accent-text' : 'text-faint'}"><Icon size={13} /></span>
          <span class="truncate {inMap ? 'text-accent-text' : ''}">{row.name}</span>
          <span class="ml-auto truncate pl-3 text-faint">{row.label}</span>
        {/if}
      </div>
    {/snippet}
  </LongList>
</section>

{#if menu}
  {#key menu}
    <Menu label={t("sounds.fileMenu")} items={filesMenu(editor)} at={menu} onclose={() => (menu = null)} />
  {/key}
{/if}
{#if here.deleting}
  <DeleteSounds {editor} {...here.deleting} />
{/if}
