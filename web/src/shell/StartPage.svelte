<script lang="ts">
/**
 * What shows while no map is open: the well on its own night, whatever the theme, and what to open beside it (mdlsvensson,
 * 2026-12-26). When the game is not found, or did not load, it asks for its folder, and the maps wait for it.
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

const { game, session, frame } = $derived(shell);
const missing = $derived(game.view === "missing" || game.view === "failed");
/** What the page waits for; empty when for nothing. */
const doing = $derived.by(() => {
  if (session.opening) return t("start.opening");
  return missing || game.view === "ready" ? "" : t("start.loading");
});

/** The logo's width and height in its own pixels. */
const art = 256;
let width = $state(0);
let height = $state(0);
// Each pixel of the logo is a whole number of the screen's, or its lines would be uneven. A new scale changes the page's size too.
const pixel = $derived.by(() => {
  const ratio = window.devicePixelRatio;
  const room = Math.min(width - 40, height - 120) / art;
  return Math.max(1, Math.floor(Math.min(2, Math.max(1, room)) * ratio)) / ratio;
});
</script>

{#snippet tile(id: string, Icon: Icon)}
  {@const { name, ready, run } = shell.command(id)}
  {@const key = shell.keyOf(id)}
  <button
    type="button"
    class="tile rounded-ui border border-line-faint bg-panel p-3.5 text-left text-normal hover:border-line hover:bg-hover disabled:pointer-events-none disabled:opacity-45"
    aria-label={name}
    disabled={ready?.() === false}
    onclick={run}
  >
    <span class="text-accent-text"><Icon size={20} /></span>
    <span class="label truncate">{name}</span>
    {#if key}<kbd class="font-mono text-[11px] leading-4 text-muted">{key}</kbd>{/if}
  </button>
{/snippet}

<main
  class="grid min-h-0 p-0 grid-cols-[minmax(296px,44fr)_minmax(400px,56fr)] text-[13px] leading-5 max-[760px]:grid-cols-1 max-[760px]:grid-rows-[300px_minmax(0,1fr)]"
>
  <div
    class="night relative grid min-h-0 min-w-0 place-items-center overflow-hidden rounded-ui"
    style:--pixel="{pixel}px"
    bind:clientWidth={width}
    bind:clientHeight={height}
  >
    <div class="flex flex-col items-center">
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
      <p class="m-0 h-5" role="status">
        {doing || [t("window.app"), frame.about?.version].filter(Boolean).join(" ")}
      </p>
    </div>
  </div>

  <div class="work min-h-0 overflow-auto">
    <div class="mx-auto flex min-h-full max-w-[720px] flex-col justify-center px-12 py-10">
      {#if missing}
        <div class="mb-7 flex gap-3 rounded-ui bg-warning-background px-3.5 py-3 text-normal">
          <span class="pt-0.5 text-warning"><TriangleAlert size={18} /></span>
          <div class="flex flex-col items-start gap-2.5">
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
        <p class="mt-0 mb-7 text-warning" role="alert">{session.problem}</p>
      {/if}

      <div class="tiles grid gap-2" role="group" aria-label={t("start.open")}>
        {@render tile("newMap", FilePlus)}
        {@render tile("openArchive", FileArchive)}
        {@render tile("openFolder", FolderOpen)}
      </div>

      <section class="mt-9">
        <div class="mb-2 flex items-baseline gap-4 border-b border-line-faint px-2 pb-2">
          <h2 class="m-0 text-[15px] leading-5 font-medium text-normal">{t("start.recent")}</h2>
          <label class="ml-auto flex items-center gap-2 self-center text-[12px] text-muted hover:text-soft">
            <!-- On the gutter a box needs its line to show. -->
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
/* The logo's letters are pale at the top, so it has a dark sky of its own in every theme. */
.night {
  background: #0a0d17 url("/moonwell-night.png") center / calc(640 * var(--pixel)) no-repeat;
  color: #88a6cb;
}
/* What to open is three tiles side by side where there is room for that, and three rows where there is not. */
.work {
  container-type: inline-size;
}
.tiles {
  grid-template-columns: repeat(3, minmax(0, 1fr));
}
.tile {
  display: grid;
  grid-template: "icon key" auto "label label" auto / 1fr auto;
  gap: 12px 8px;
}
.label {
  grid-area: label;
}
@container (width < 560px) {
  .tiles {
    grid-template-columns: minmax(0, 1fr);
  }
  .tile {
    grid-template: "icon label key" auto / auto 1fr auto;
    align-items: center;
    padding-block: 9px;
  }
}
.night,
.night img {
  image-rendering: pixelated;
}
</style>
