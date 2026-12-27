<script lang="ts">
/**
 * What shows while no map is open: the well in its own night, whatever the theme, and what to open beside it (mdlsvensson,
 * 2026-12-27). When the game is not found, or did not load, it asks for its folder, and the maps wait for it.
 */
import FileArchive from "@lucide/svelte/icons/file-archive";
import FilePlus from "@lucide/svelte/icons/file-plus";
import FolderOpen from "@lucide/svelte/icons/folder-open";
import TriangleAlert from "@lucide/svelte/icons/triangle-alert";
import { type Icon, t } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import RecentMaps from "./RecentMaps.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const { game, session } = $derived(shell);
const missing = $derived(game.view === "missing" || game.view === "failed");
/** What the page waits for; empty when for nothing. */
const doing = $derived.by(() => {
  if (session.opening) return t("start.opening");
  return missing || game.view === "ready" ? "" : t("start.loading");
});

/** The logo's width and height in its own pixels. */
const art = 256;
/** What the page needs beside the logo, and over and under it. */
const beside = 520;
const around = 80;
let width = $state(0);
let height = $state(0);
// Each pixel of the logo is a whole number of the screen's, or its lines would be uneven. A new scale changes the page's size too.
const pixel = $derived.by(() => {
  const ratio = window.devicePixelRatio;
  const room = Math.min(width - beside, height - around) / art;
  return Math.max(1, Math.floor(Math.min(2, Math.max(1, room)) * ratio)) / ratio;
});
</script>

{#snippet action(id: string, Icon: Icon)}
  {@const { name, ready, run } = shell.command(id)}
  {@const key = shell.keyOf(id)}
  <button
    type="button"
    class="group flex h-11 w-full items-center gap-3.5 rounded-ui px-2.5 text-left text-normal hover:bg-hover disabled:pointer-events-none disabled:opacity-45"
    aria-label={name}
    disabled={ready?.() === false}
    onclick={run}
  >
    <span class="shrink-0 text-accent-text group-hover:text-accent"><Icon size={20} /></span>
    <span class="min-w-0 flex-1 truncate text-[16px] font-medium">{name}</span>
    {#if key}<kbd class="shrink-0 font-mono text-[11px] leading-4 text-muted">{key}</kbd>{/if}
  </button>
{/snippet}

<main
  class="night relative isolate grid min-h-0 grid-cols-[auto_minmax(0,1fr)] gap-0 overflow-hidden rounded-ui p-0 text-[14px] leading-5 text-soft max-[760px]:grid-cols-1 max-[760px]:grid-rows-[auto_minmax(0,1fr)]"
  style:--pixel="{pixel}px"
  bind:clientWidth={width}
  bind:clientHeight={height}
>
  <div class="grid place-items-center max-[760px]:pt-3">
    <div class="logo relative">
      <h1 class="m-0">
        <picture>
          <source srcset="./moonwell-still.png" media="(prefers-reduced-motion: reduce)" />
          <img
            src="./moonwell.gif"
            alt={t("window.app")}
            class="block"
            style:width="{art * pixel}px"
            style:height="{art * pixel}px"
            draggable="false"
          />
        </picture>
      </h1>
      <p class="absolute inset-x-0 top-full m-0 text-center" role="status">{doing}</p>
    </div>
  </div>

  <div class="min-h-0 overflow-auto">
    <div class="work flex min-h-full flex-col justify-center py-6">
      {#if missing}
        <div class="mb-5 flex gap-3 rounded-ui bg-warning-background px-3.5 py-3 text-normal">
          <span class="pt-0.5 text-warning"><TriangleAlert size={18} /></span>
          <div class="flex min-w-0 flex-col items-start gap-2.5 wrap-anywhere">
            <p class="m-0">{t("start.noGame")}</p>
            {#if game.state && game.state.error !== null}
              <p class="m-0 text-warning">
                {t("start.gameFailed", { folder: game.state.folder ?? "", error: game.state.error })}
              </p>
            {/if}
            {#if game.problem}<p class="m-0 text-warning">{game.problem}</p>{/if}
            <button
              type="button"
              class="inline-flex items-center gap-2 rounded-ui bg-button px-3 py-1 text-normal hover:brightness-110"
              onclick={game.choose}
            >
              <FolderOpen size={16} />
              {t("start.chooseGame")}
            </button>
          </div>
        </div>
      {/if}

      {#if session.problem}
        <p class="clear mt-0 mb-5 px-2.5 wrap-anywhere text-warning" role="alert">{session.problem}</p>
      {/if}

      <div class="clear" role="group" aria-label={t("start.open")}>
        {@render action("newMap", FilePlus)}
        {@render action("openArchive", FileArchive)}
        {@render action("openFolder", FolderOpen)}
      </div>

      <section class="clear mt-5">
        <div class="mb-1 flex h-9 items-center justify-between gap-4 border-b border-line-faint px-2.5">
          <h2 class="m-0 text-[14px] leading-5 font-medium text-normal">{t("start.recent")}</h2>
          <label class="flex cursor-pointer items-center gap-2 text-[12px] leading-4 hover:text-normal">
            <input
              type="checkbox"
              class="border-line hover:border-muted"
              bind:checked={settings.reopenLastMap}
            />
            {t("start.reopen")}
          </label>
        </div>
        <RecentMaps {shell} />
      </section>
    </div>
  </div>
</main>

<style>
/* The logo's letters are pale at the top, so the page is a dark night in every theme, and has the colours that show on it. */
.night {
  --text-normal: #d6edf6;
  --text-soft: #a8cae6;
  --text-muted: #88a6cb;
  --text-faint: #6b87ab;
  --border-normal: #3d5f86;
  --border-faint: #24405f;
  --background-field: #101b2e;
  --background-hover: rgb(124 171 214 / 0.12);
  --background-button: #1f4a78;
  --accent-normal: #28e4f8;
  --accent-text: #7cabd6;
  --state-warning: #ff9a94;
  --state-warning-background: #2e1a29;
  padding-inline-start: max(24px, (100% - 1060px) / 2);
  background: #0a0d17;
  color-scheme: dark;
}
/* What glows is the well: its light is behind the logo wherever that is. The stars are all over the page, but not under text. */
.night::before,
.clear::before,
.logo::before {
  position: absolute;
  image-rendering: pixelated;
  content: "";
  pointer-events: none;
}
.night::before {
  z-index: -3;
  inset: 0;
  background: url("/moonwell-stars.png") center / calc(640 * var(--pixel));
}
.clear {
  position: relative;
}
.clear::before {
  z-index: -2;
  inset: 0;
  background: #0a0d17;
}
.logo::before {
  z-index: -1;
  inset: 50% auto auto 50%;
  width: calc(596 * var(--pixel));
  height: calc(494 * var(--pixel));
  translate: -50% -50%;
  background: url("/moonwell-glow.png") center / 100% 100%;
}
.logo img {
  image-rendering: pixelated;
}
/* The picture has empty rows over and under the logo. */
.logo h1 {
  margin-block: calc(-17 * var(--pixel)) calc(-11 * var(--pixel));
}
.work {
  max-width: 572px;
  padding-inline: 56px 24px;
}
.night input:checked {
  --text-normal: #0a0d17;
  border-color: transparent;
  background: var(--accent-text);
}
@media (width <= 760px) {
  .night {
    padding-inline-start: 0;
  }
  .work {
    max-width: 540px;
    margin-inline: auto;
    padding-inline: 24px;
  }
}
</style>
