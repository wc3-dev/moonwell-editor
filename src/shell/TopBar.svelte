<script lang="ts">
/**
 * The top of the window, in one row: back and forward, the menus, the switch between the editors, the open map's name, Play, and
 * the window's buttons. The window treats a drag region as its caption: dragging and snapping it, a double click to maximize, its
 * menu on a right click. In a browser there is no window, and no buttons for it.
 */
import ArrowLeft from "@lucide/svelte/icons/arrow-left";
import ArrowRight from "@lucide/svelte/icons/arrow-right";
import Copy from "@lucide/svelte/icons/copy";
import Minus from "@lucide/svelte/icons/minus";
import Play from "@lucide/svelte/icons/play";
import Square from "@lucide/svelte/icons/square";
import X from "@lucide/svelte/icons/x";
import { IconButton, Menu, type MenuName, menuNames, nameWithKey, t } from "../controls/index.ts";
import type { Step } from "./history.svelte.ts";
import { titleOf } from "./names.ts";
import type { EditorShell } from "./shell.svelte.ts";

type Way = "back" | "forward";

let { shell }: { shell: EditorShell } = $props();

const info = $derived(shell.map?.info);
const window = $derived(shell.frame.state);
const steps = $derived<Record<Way, Step[]>>({
  back: shell.history.behind,
  forward: shell.history.ahead,
});

const names: Record<MenuName, string> = {
  file: t("menu.title.file"),
  edit: t("menu.title.edit"),
  view: t("menu.title.view"),
  map: t("menu.title.map"),
  help: t("menu.title.help"),
};
const titles: Record<MenuName, HTMLElement | undefined> = $state({
  file: undefined,
  edit: undefined,
  view: undefined,
  map: undefined,
  help: undefined,
});
/** The menu that is open. */
let open = $state.raw<MenuName | null>(null);
/** The menu that opened under the mouse, in the place of another. The click that follows is for it to be open. */
let hovered: MenuName | null = null;
$effect(() => {
  if (open === "file") void shell.recent.load();
});

function clickMenu(name: MenuName): void {
  open = open === name && hovered !== name ? null : name;
  hovered = null;
}

function enterMenu(name: MenuName): void {
  if (open === null || open === name) return;
  open = name;
  hovered = name;
}

/** The menu beside the open one, round the ends. */
function goBeside(by: 1 | -1): void {
  if (!open) return;
  const at = menuNames.indexOf(open) + by + menuNames.length;
  open = menuNames[at % menuNames.length] ?? null;
}

// The history hangs from an arrow that is held down.
let listing = $state.raw<{ way: Way; arrow: HTMLElement } | null>(null);
let holding: ReturnType<typeof setTimeout> | undefined;
// Whether the press did something else than go a step.
let spent = false;

function press(way: Way, arrow: HTMLElement): void {
  spent = listing !== null;
  listing = null;
  clearTimeout(holding);
  if (spent) return;
  holding = setTimeout(() => {
    spent = true;
    listing = { way, arrow };
  }, 450);
}

function release(way: Way): void {
  clearTimeout(holding);
  if (!spent) shell.walk(way === "back" ? -1 : 1);
  spent = false;
}

// As Windows' own, these take no keyboard focus.
const button =
  "flex items-center justify-center self-stretch text-muted outline-none hover:bg-hover hover:text-normal disabled:text-faint disabled:opacity-50 disabled:hover:bg-transparent [app-region:no-drag]";
</script>

{#snippet arrow(way: Way)}
  {@const Icon = way === "back" ? ArrowLeft : ArrowRight}
  <button
    type="button"
    class="{button} w-7"
    tabindex="-1"
    title={t("topBar.hold", { name: shell.nameWithKey(way) })}
    aria-label={shell.command(way).name}
    disabled={steps[way].length === 0}
    onpointerdown={(event) => event.button === 0 && press(way, event.currentTarget)}
    onpointerleave={() => clearTimeout(holding)}
    onclick={() => release(way)}
    oncontextmenu={(event) => (listing = { way, arrow: event.currentTarget })}
  >
    <Icon size={14} strokeWidth={1.75} />
  </button>
{/snippet}

<!-- The switch is in the middle of the window where there is room for that, and beside the menus where there is not. -->
<header
  class="top-bar relative grid min-w-0 grid-cols-[minmax(max-content,1fr)_auto_minmax(0,1fr)] items-center select-none [app-region:drag]"
>
  <div class="flex items-center self-stretch">
    {@render arrow("back")}
    {@render arrow("forward")}
    <div class="ml-1 flex items-center gap-px self-stretch" role="group" aria-label={t("topBar.menus")}>
      {#each menuNames as name (name)}
        <button
          type="button"
          class="dropdown rounded-[2px] border border-transparent px-2 py-0.5 text-soft hover:bg-hover hover:text-normal [app-region:no-drag]"
          aria-haspopup="menu"
          aria-expanded={open === name}
          bind:this={titles[name]}
          onclick={() => clickMenu(name)}
          onpointerenter={() => enterMenu(name)}
        >
          {names[name]}
        </button>
      {/each}
    </div>
  </div>
  <div
    class="flex items-center gap-0.5 px-2 [app-region:no-drag]"
    role="group"
    aria-label={t("topBar.pages")}
  >
    {#each shell.subjects as subject (subject.page.id)}
      {@const { id, name, icon: Icon } = subject.page}
      {@const shows = shell.page === subject.page}
      {@const empty = subject.page.empty?.() ?? ""}
      <button
        type="button"
        class="tool-button flex items-center gap-1.5 px-2 {shows
          ? 'text-accent-text'
          : 'text-muted hover:text-normal disabled:opacity-50 disabled:hover:text-muted'}"
        title={empty || nameWithKey(shell, name, id)}
        aria-label={name}
        aria-pressed={shows}
        disabled={shell.page === null || empty !== ""}
        onclick={() => shell.show(id)}
      >
        <Icon size={16} />
        <span class="max-[1040px]:hidden">{subject.page.short ?? name}</span>
      </button>
    {/each}
  </div>
  <div class="flex min-w-0 items-center justify-end self-stretch">
    <span class="min-w-0 truncate px-2" title={info?.path}>
      {#if info}
        <b class="font-semibold text-normal">{titleOf(info)}</b>
      {:else}
        <span class="text-muted">{t("window.app")}</span>
      {/if}
    </span>
    {#if shell.console}
      {@const { playing } = shell.console}
      {@const play = shell.command("play")}
      <div class="flex shrink-0 items-center gap-0.5 px-1 [app-region:no-drag]" role="group">
        {#if playing}
          <IconButton
            name={shell.command("stopGame").name}
            title={shell.nameWithKey("stopGame")}
            icon={Square}
            size={12}
            class="rounded-ui p-1.5"
            onclick={() => shell.command("stopGame").run()}
          />
        {/if}
        <button
          type="button"
          class="tool-button flex items-center gap-1.5 px-2 text-muted hover:text-normal disabled:opacity-50 disabled:hover:text-muted"
          title={playing ? t("play.again") : shell.nameWithKey("play")}
          aria-label={play.name}
          disabled={!play.ready?.()}
          onclick={() => play.run()}
        >
          <Play size={14} />
          <span class="max-[1040px]:hidden">{play.name}</span>
        </button>
      </div>
    {/if}
    {#if window}
      {@const maximizing = window.maximized ? t("topBar.restore") : t("topBar.maximize")}
      <!-- Over the veil of a dialog. A press on them leaves the focus where it is. -->
      <div
        class="pointer-events-auto relative z-45 flex shrink-0 self-stretch"
        role="presentation"
        data-window-buttons
        onmousedown={(event) => event.preventDefault()}
      >
        <button
          type="button"
          class="{button} w-[42px] shrink-0"
          tabindex="-1"
          title={t("topBar.minimize")}
          aria-label={t("topBar.minimize")}
          onclick={shell.frame.minimize}
        >
          <Minus size={14} strokeWidth={1.5} />
        </button>
        <button
          type="button"
          class="{button} w-[42px] shrink-0"
          tabindex="-1"
          title={maximizing}
          aria-label={maximizing}
          onclick={shell.frame.maximize}
        >
          {#if window.maximized}
            <Copy size={11} strokeWidth={1.5} class="-scale-x-100" />
          {:else}
            <Square size={11} strokeWidth={1.5} />
          {/if}
        </button>
        <button
          type="button"
          class="{button} w-[42px] shrink-0"
          tabindex="-1"
          title={t("topBar.close")}
          aria-label={t("topBar.close")}
          onclick={shell.frame.close}
        >
          <X size={15} strokeWidth={1.5} />
        </button>
      </div>
    {/if}
  </div>
  <!-- The window's top edge, which resizes it, over the buttons too: it is last, so their regions do not cut it. -->
  {#if window && !window.maximized}
    <div class="absolute inset-x-0 top-0 z-10 h-1 [app-region:drag]" aria-hidden="true"></div>
  {/if}
</header>

{#if open && titles[open]}
  {#key open}
    <Menu
      label={names[open]}
      items={shell.menuOf(open)}
      at={titles[open] as HTMLElement}
      joined
      onbeside={goBeside}
      onclose={() => (open = null)}
    />
  {/key}
{/if}

{#if listing}
  {@const { way, arrow } = listing}
  <Menu
    label={t("topBar.history")}
    items={steps[way].map(({ visit, by }) => ({
      name: visit.place.name(),
      note: visit.place.note,
      run: () => shell.walk(by),
    }))}
    at={arrow}
    onclose={() => (listing = null)}
  />
{/if}
