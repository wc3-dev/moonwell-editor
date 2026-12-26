<script lang="ts">
/**
 * What shows while no map is open, laid out as VS Code's welcome page (mdlsvensson, 2026-11-03). When the game is not
 * found, or did not load, it asks for its folder, and the maps wait for it.
 */
import CommandIcon from "@lucide/svelte/icons/command";
import FileArchive from "@lucide/svelte/icons/file-archive";
import FilePlus from "@lucide/svelte/icons/file-plus";
import FolderOpen from "@lucide/svelte/icons/folder-open";
import Settings from "@lucide/svelte/icons/settings";
import TriangleAlert from "@lucide/svelte/icons/triangle-alert";
import { type Icon, t } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import RecentMaps from "./RecentMaps.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const { game, session, frame } = $derived(shell);
</script>

{#snippet heading(text: string)}
  <h2 class="mt-8 mb-1.5 text-[16px] leading-[22px] font-normal text-normal first:mt-0">{text}</h2>
{/snippet}

{#snippet entry(id: string, Icon: Icon, label: string)}
  {@const { ready, run } = shell.command(id)}
  {@const key = shell.keyOf(id)}
  <button
    type="button"
    class="flex w-full items-center gap-2 py-[3px] text-left text-accent-text hover:underline disabled:opacity-45 disabled:hover:no-underline"
    aria-label={label}
    disabled={ready?.() === false}
    onclick={run}
  >
    <Icon size={16} />
    {label}
    {#if key}
      <kbd class="ml-auto rounded-ui border border-line px-1.5 font-mono text-[11px] leading-4 text-muted">{key}</kbd>
    {/if}
  </button>
{/snippet}

<main class="min-h-0 overflow-auto text-[13px] leading-5">
  <div class="mx-auto max-w-[640px] px-14 pt-16 pb-8">
    <header class="mb-10 flex items-center gap-4">
      <img src="./logo.svg" alt="" width="56" height="56" />
      <div>
        <h1 class="m-0 text-[28px] leading-[34px] font-normal text-normal">{t("window.app")}</h1>
        <p class="m-0 text-[16px] leading-[22px] text-muted">
          {[t("window.about"), frame.about?.version].filter(Boolean).join(" · ")}
        </p>
      </div>
    </header>

    {#if game.view === "missing" || game.view === "failed"}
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
    {:else if game.view !== "ready"}
      <p class="mt-0 mb-7 text-muted">{t("start.loading")}</p>
    {/if}

    {#if session.problem}
      <p class="mt-0 mb-7 text-warning" role="alert">{session.problem}</p>
    {/if}

    <section>
      {@render heading(t("start.open"))}
      {@render entry("newMap", FilePlus, t("start.newMap"))}
      {@render entry("openFolder", FolderOpen, session.opening ? t("start.opening") : t("start.openFolder"))}
      {@render entry("openArchive", FileArchive, t("start.openArchive"))}
      {@render entry("settings", Settings, t("start.settings"))}
      {@render entry("commandPalette", CommandIcon, t("start.commands"))}
      {@render heading(t("start.recent"))}
      <RecentMaps {shell} />
    </section>

    <footer class="mt-12 flex justify-center">
      <label class="flex items-center gap-2">
        <!-- On the gutter a box needs its line to show. -->
        <input
          type="checkbox"
          class="border-line hover:border-muted"
          bind:checked={settings.reopenLastMap}
        />
        {t("start.reopen")}
      </label>
    </footer>
  </div>
</main>
