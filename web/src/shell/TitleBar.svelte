<script lang="ts">
/**
 * The window's title bar (mdlsvensson, 2026-10-27), as thin as Windows draws a maximized window's. The window treats a
 * drag region as its caption: dragging and snapping it, a double click to maximize, its menu on a right click. In a browser
 * there is no window, and no buttons for it.
 */
import ArrowLeft from "@lucide/svelte/icons/arrow-left";
import ArrowRight from "@lucide/svelte/icons/arrow-right";
import Copy from "@lucide/svelte/icons/copy";
import Minus from "@lucide/svelte/icons/minus";
import Square from "@lucide/svelte/icons/square";
import X from "@lucide/svelte/icons/x";
import { Menu, t } from "../controls/index.ts";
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
  "flex items-center justify-center text-muted outline-none hover:bg-hover hover:text-normal disabled:text-faint disabled:opacity-50 disabled:hover:bg-transparent [app-region:no-drag]";
const tag =
  "flex h-4 shrink-0 items-center rounded-ui border border-line px-1 pt-px text-small text-muted";
</script>

{#snippet arrow(way: Way)}
  {@const Icon = way === "back" ? ArrowLeft : ArrowRight}
  <button
    type="button"
    class="{button} w-8"
    tabindex="-1"
    title={t("titleBar.hold", { name: shell.nameWithKey(way) })}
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

<div class="relative flex min-w-0 items-stretch bg-gutter select-none [app-region:drag]">
  <img src="./logo.svg" alt="" class="mx-2 size-4 self-center" draggable="false" />
  {@render arrow("back")}
  {@render arrow("forward")}
  <!-- Every piece is on one centre line (mdlsvensson, 2026-10-27): one line height, and the tags as boxes of a fixed height. -->
  <span class="flex min-w-0 flex-1 items-center gap-1.5 overflow-hidden px-2 leading-none">
    {#if info}
      <b class="shrink-0 font-semibold text-normal">{titleOf(info)}</b>
      <span class={tag}>{info.archive ? t("titleBar.archive") : t("titleBar.folder")}</span>
      {#if info.expansion !== null}
        <span class={tag} title={info.expansion ? t("titleBar.expansionMore") : t("titleBar.rocMore")}>
          {info.expansion ? t("titleBar.expansion") : t("titleBar.roc")}
        </span>
      {/if}
      <span class="min-w-0 truncate text-faint">{info.path}</span>
    {:else}
      <span class="text-muted">{t("window.app")}</span>
    {/if}
  </span>
  {#if window}
    {@const maximizing = window.maximized ? t("titleBar.restore") : t("titleBar.maximize")}
    <button
      type="button"
      class="{button} w-[46px]"
      tabindex="-1"
      title={t("titleBar.minimize")}
      aria-label={t("titleBar.minimize")}
      onclick={shell.frame.minimize}
    >
      <Minus size={14} strokeWidth={1.5} />
    </button>
    <button
      type="button"
      class="{button} w-[46px]"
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
      class="{button} w-[46px]"
      tabindex="-1"
      title={t("titleBar.close")}
      aria-label={t("titleBar.close")}
      onclick={shell.frame.close}
    >
      <X size={15} strokeWidth={1.5} />
    </button>
    <!-- The window's top edge, which resizes it, over the buttons too: it is last, so their regions do not cut it. -->
    {#if !window.maximized}
      <div class="absolute inset-x-0 top-0 z-10 h-1 [app-region:drag]" aria-hidden="true"></div>
    {/if}
  {/if}
</div>

{#if listing}
  <Menu
    label={t("titleBar.history")}
    items={steps[listing.way].map(({ visit, by }) => ({
      name: visit.place.name(),
      note: visit.place.note,
      run: () => shell.walk(by),
    }))}
    at={listing.arrow}
    onclose={() => (listing = null)}
  />
{/if}
