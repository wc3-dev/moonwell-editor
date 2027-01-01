<script lang="ts">
/** What shows where a campaign would be, while none is open: what makes one or opens one, and those opened last. */
import { editorIcons, type Icon, icons, t } from "../controls/index.ts";
import { isCampaign } from "./names.ts";
import RecentMaps from "./RecentMaps.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const { session } = $derived(shell);
</script>

{#snippet action(id: string, Icon: Icon)}
  {@const { name, ready, run } = shell.command(id)}
  <button
    type="button"
    class="flex h-9 w-full items-center gap-3 rounded-ui px-2.5 text-left text-normal hover:bg-hover disabled:opacity-45 disabled:hover:bg-transparent"
    title={shell.nameWithKey(id)}
    aria-label={name}
    disabled={ready?.() === false}
    onclick={run}
  >
    <span class="shrink-0 text-accent-text"><Icon size={18} /></span>
    <span class="truncate font-medium">{name}</span>
  </button>
{/snippet}

<section class="grid min-h-0 overflow-auto rounded-ui bg-panel" aria-label={t("campaign.page")}>
  <div class="m-auto flex w-full max-w-[460px] flex-col p-6">
    <h1 class="m-0 px-2.5 text-[16px] leading-6 font-medium text-normal">{t("campaign.none")}</h1>
    <p class="mt-1 mb-3 px-2.5 text-muted">{t("campaign.noneText")}</p>
    {#if session.problem}
      <p class="mt-0 mb-3 px-2.5 wrap-anywhere text-warning" role="alert">{session.problem}</p>
    {/if}
    {@render action("newCampaign", editorIcons.campaign)}
    {@render action("openCampaign", icons.folderOpen)}
    {#if shell.recent.maps?.some(({ path }) => isCampaign(path))}
      <h2 class="mt-4 mb-1 border-b border-line-faint px-2.5 pb-1 text-[13px] leading-5 font-medium text-soft">
        {t("campaign.recent")}
      </h2>
    {/if}
    <RecentMaps {shell} campaigns />
  </div>
</section>
