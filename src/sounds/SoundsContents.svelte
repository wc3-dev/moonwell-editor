<script lang="ts">
/**
 * The contents of the sound editor: the map's sounds, and its music under them. A click chooses one, with Ctrl beside what is
 * chosen already and with Shift up to it, and a double click plays it.
 */
import AudioLines from "@lucide/svelte/icons/audio-lines";
import Music from "@lucide/svelte/icons/music";
import type { SoundView } from "../bridge/index.ts";
import {
  boxLook,
  FilterBox,
  LongList,
  Menu,
  type MenuPlace,
  renameBox,
  t,
} from "../controls/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";
import { soundsMenu } from "./menus.ts";

let { editor }: { editor: SoundEditor } = $props();

type Line = { heading: string; count: number } | { sound: SoundView };

const { here } = $derived(editor);
const rowHeight = 22;

const lines = $derived.by(() => {
  const music = editor.found.filter((sound) => sound.music);
  const sounds = editor.found.filter((sound) => !sound.music);
  const under = (heading: string, all: SoundView[]): Line[] =>
    all.length > 0 ? [{ heading, count: all.length }, ...all.map((sound) => ({ sound }))] : [];
  return [...under(t("sounds.sounds"), sounds), ...under(t("sounds.music"), music)];
});

let list: LongList<Line> | undefined = $state();
let menu = $state.raw<MenuPlace | null>(null);

const lineOf = (number: number | string | null) =>
  lines.findIndex((line) => "sound" in line && line.sound.number === number);

// What was chosen elsewhere, such as by using a file, comes into view, and so does the box of a new name. Only once: an edit makes
// new lines, and leaves the scroll alone.
const lastLine = $derived(lineOf(here.last));
const renamedLine = $derived(lineOf(here.renaming));
$effect(() => list?.show(lastLine));
$effect(() => list?.show(renamedLine));

function pick(sound: SoundView, event?: MouseEvent): void {
  list?.focus();
  editor.pick(sound.number, event);
}

function openMenu(sound: SoundView, at: MenuPlace): void {
  if (!here.numbers.includes(sound.number)) pick(sound);
  // The press gave the focus to the row, which would keep Space for itself.
  list?.focus();
  menu = at;
}

function onkeydown(event: KeyboardEvent): void {
  const at = editor.found.findIndex(({ number }) => number === here.last);
  const last = editor.found.length - 1;
  const to = { ArrowUp: at < 0 ? 0 : at - 1, ArrowDown: at + 1, Home: 0, End: last }[event.key];
  if (to === undefined) return;
  event.preventDefault();
  const next = editor.found[to];
  if (next) editor.pick(next.number);
}
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("sounds.contents")}>
  <div class="p-[3px]">
    <FilterBox label={t("sounds.filter")} bind:text={here.filter} bind:asked={editor.asksFilter} />
  </div>
  {#if editor.problem}
    <p class="m-0 px-2.5 pb-1.5 text-warning">{editor.problem}</p>
  {:else if editor.all && lines.length === 0}
    <p class="m-0 px-2.5 text-muted">
      {here.filter ? t("tree.noMatch", { filter: here.filter }) : t("sounds.none")}
    </p>
  {/if}
  <LongList
    label={t("sounds.contents")}
    role="listbox"
    items={lines}
    keyOf={(line) => ("sound" in line ? `${line.sound.number}` : line.heading)}
    {rowHeight}
    bind:this={list}
    {onkeydown}
  >
    {#snippet row(line)}
      {#if "heading" in line}
        <div class="flex items-center px-2.5 font-semibold" style:height="{rowHeight}px" role="presentation">
          <span class="truncate">{line.heading}</span>
          <span class="ml-auto font-mono text-mono font-normal text-faint">{line.count}</span>
        </div>
      {:else}
        {@const { sound } = line}
        {@const on = here.numbers.includes(sound.number)}
        {@const Icon = sound.music ? Music : AudioLines}
        <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
        <div
          class="flex items-center gap-1.5 pr-2.5 pl-4 whitespace-nowrap {on
            ? 'bg-selection text-normal'
            : 'text-soft hover:bg-hover'}"
          style:height="{rowHeight}px"
          role="option"
          aria-selected={on}
          tabindex="-1"
          title={sound.path}
          onclick={(event) => pick(sound, event)}
          ondblclick={editor.playing.play}
          oncontextmenu={(event) => {
            event.preventDefault();
            openMenu(sound, { x: event.clientX, y: event.clientY });
          }}
        >
          <span class="shrink-0 text-muted"><Icon size={13} /></span>
          {#if here.renaming === sound.number}
            <input
              class="min-w-0 flex-1 px-1 {boxLook()}"
              value={sound.name}
              aria-label={t("sounds.name")}
              spellcheck="false"
              onclick={(event) => event.stopPropagation()}
              ondblclick={(event) => event.stopPropagation()}
              {@attach renameBox((name) => editor.renamed(sound.number, name), () => list)}
            />
          {:else}
            <span class="truncate {sound.changed && !on ? 'text-changed' : ''}">{sound.name}</span>
          {/if}
        </div>
      {/if}
    {/snippet}
  </LongList>
</aside>

{#if menu}
  {#key menu}
    <Menu label={t("sounds.menu")} items={soundsMenu(editor)} at={menu} onclose={() => (menu = null)} />
  {/key}
{/if}
