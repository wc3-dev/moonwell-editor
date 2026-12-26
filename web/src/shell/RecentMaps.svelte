<script lang="ts">
/** The maps opened last, the latest first. One that is gone stays until the user takes it off. */
import X from "@lucide/svelte/icons/x";
import { errorText, type RecentMap } from "../bridge/index.ts";
import { Dialog, DialogButton, t } from "../controls/index.ts";
import { placeOf } from "./names.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const { maps } = $derived(shell.recent);
// The map that is gone, while the dialog asks whether to take it off.
let gone = $state.raw<RecentMap | null>(null);

// svelte-ignore state_referenced_locally
void shell.recent.load();

function open(map: RecentMap): void {
  if (map.found) void shell.session.open(map.path);
  else gone = map;
}

async function forget(map: RecentMap): Promise<void> {
  gone = null;
  try {
    await shell.recent.forget(map);
  } catch (error) {
    shell.say(errorText(error), { warn: true });
  }
}
</script>

{#if maps?.length === 0}
  <p class="m-0 px-2 py-1 text-muted">{t("start.noRecent")}</p>
{:else if maps}
  <ul class="m-0 list-none p-0" aria-label={t("start.recent")}>
    {#each maps as map (map.path)}
      {@const { name, folder } = placeOf(map.path)}
      <li class="group flex min-w-0 items-center rounded-ui pr-1.5 hover:bg-hover">
        <button
          type="button"
          class="flex min-w-0 flex-1 flex-col px-2 py-1 text-left disabled:opacity-45"
          aria-label={name}
          title={map.found ? map.path : t("start.gone", { path: map.path })}
          disabled={!shell.canOpen}
          onclick={() => open(map)}
        >
          <span class="max-w-full truncate {map.found ? 'font-semibold text-normal' : 'text-muted'}">{name}</span>
          <span class="max-w-full truncate font-mono text-[11px] leading-4 {map.found ? 'text-muted/75' : 'text-faint'}">
            {folder}
          </span>
        </button>
        <button
          type="button"
          class="shrink-0 rounded-ui p-0.5 text-muted opacity-0 group-hover:opacity-100 focus-visible:opacity-100 hover:text-normal"
          title={t("start.forget", { name })}
          aria-label={t("start.forget", { name })}
          onclick={() => forget(map)}
        >
          <X size={14} />
        </button>
      </li>
    {/each}
  </ul>
{/if}

{#if gone}
  {@const map = gone}
  <Dialog title={t("start.gone.title")} oncancel={() => (gone = null)}>
    <p class="m-0">{t("start.gone.text", { path: map.path })}</p>
    {#snippet actions()}
      <DialogButton onclick={() => (gone = null)}>{t("dialog.cancel")}</DialogButton>
      <DialogButton look="primary" onclick={() => forget(map)}>{t("start.gone.remove")}</DialogButton>
    {/snippet}
  </Dialog>
{/if}
