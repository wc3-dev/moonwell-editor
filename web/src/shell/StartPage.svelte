<script lang="ts">
/** What shows while no map is open. When the game is not found, or did not load, it asks for its folder. */
import FileArchive from "@lucide/svelte/icons/file-archive";
import FolderOpen from "@lucide/svelte/icons/folder-open";
import TriangleAlert from "@lucide/svelte/icons/triangle-alert";
import { type Icon, t } from "../controls/index.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const game = $derived(shell.game);
const session = $derived(shell.session);
</script>

{#snippet entry(id: string, Icon: Icon, label: string)}
  {@const command = shell.command(id)}
  <button
    type="button"
    class="flex items-center gap-2 py-[3px] text-accent-text hover:underline disabled:opacity-45 disabled:hover:no-underline"
    disabled={command.ready?.() === false}
    onclick={() => command.run()}
  >
    <Icon size={16} />
    {label}
  </button>
{/snippet}

<main class="min-h-0 overflow-auto text-[13px] leading-5">
  <div class="mx-auto max-w-[640px] px-14 pt-16 pb-8">
    <header class="mb-10 flex items-center gap-4">
      <img src="./logo.svg" alt="" width="56" height="56" />
      <div>
        <h1 class="m-0 text-[28px] leading-[34px] font-normal text-normal">{t("window.app")}</h1>
        <p class="m-0 text-[16px] leading-[22px] text-muted">{t("start.about")}</p>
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

    {@render entry("openFolder", FolderOpen, session.opening ? t("start.opening") : t("start.openFolder"))}
    {@render entry("openArchive", FileArchive, t("start.openArchive"))}
  </div>
</main>
