<script lang="ts">
/** The maps opened last, the latest first. One that is gone stays until the user takes it off. */
import X from "@lucide/svelte/icons/x";
import { errorText, part, type RecentMap } from "../bridge/index.ts";
import { Dialog, DialogButton, t } from "../controls/index.ts";
import { placeOf } from "./names.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const messages = part("settings");
let maps = $state.raw<RecentMap[] | null>(null);
// The map that is gone, while the dialog asks whether to take it off.
let gone = $state.raw<RecentMap | null>(null);

messages.recentMaps().then(
  (known) => (maps = known),
  () => (maps = []),
);

function open(map: RecentMap): void {
  if (map.found) void shell.session.open(map.path);
  else gone = map;
}

async function forget({ path }: RecentMap): Promise<void> {
  gone = null;
  try {
    maps = await messages.forgetMap({ path });
  } catch (error) {
    shell.say(errorText(error), { warn: true });
  }
}
</script>

{#if maps?.length === 0}
  <p class="m-0 text-muted">{t("start.noRecent")}</p>
{:else if maps}
  <ul class="m-0 list-none p-0" aria-label={t("start.recent")}>
    {#each maps as map (map.path)}
      {@const { name, folder } = placeOf(map.path)}
      <li class="group flex min-w-0 items-center gap-2.5 py-0.5">
        <button
          type="button"
          class="shrink-0 hover:underline disabled:opacity-45 disabled:hover:no-underline {map.found
            ? 'text-accent-text'
            : 'text-faint'}"
          title={map.found ? map.path : t("start.gone", { path: map.path })}
          disabled={!shell.canOpen}
          onclick={() => open(map)}
        >
          {name}
        </button>
        <span class="min-w-0 truncate text-muted">{folder}</span>
        <button
          type="button"
          class="ml-auto shrink-0 rounded-ui p-0.5 text-muted opacity-0 group-hover:opacity-100 focus-visible:opacity-100 hover:bg-hover hover:text-normal"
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
