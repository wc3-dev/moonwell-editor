<script lang="ts">
/** The maps opened last, the latest first, a row for each. One that is gone stays until the user takes it off. */
import FileArchive from "@lucide/svelte/icons/file-archive";
import FileQuestionMark from "@lucide/svelte/icons/file-question-mark";
import Folder from "@lucide/svelte/icons/folder";
import X from "@lucide/svelte/icons/x";
import type { RecentMap } from "../bridge/index.ts";
import { Dialog, DialogButton, t, tried } from "../controls/index.ts";
import { placeOf } from "./names.ts";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const { maps } = $derived(shell.recent);
// The map that is gone, while the dialog asks whether to take it off.
let gone = $state.raw<RecentMap | null>(null);

// svelte-ignore state_referenced_locally
void shell.recent.load();

async function open(map: RecentMap): Promise<void> {
  if (map.found || (await shell.recent.isThere(map))) await shell.session.open(map.path);
  else gone = map;
}

async function forget(map: RecentMap): Promise<void> {
  gone = null;
  await tried(shell, () => shell.recent.forget(map));
}
</script>

<!-- What was done elsewhere meanwhile, such as to connect a drive or to delete a map. -->
<svelte:window onfocus={() => void shell.recent.load()} />

{#if maps?.length === 0}
  <p class="m-0 px-2.5 py-1.5 text-muted">{t("start.noRecent")}</p>
{:else if maps}
  <ul class="m-0 list-none p-0" aria-label={t("start.recent")}>
    {#each maps as map (map.path)}
      {@const { name, folder } = placeOf(map.path)}
      {@const Icon = !map.found ? FileQuestionMark : map.archive ? FileArchive : Folder}
      <li class="group relative rounded-ui hover:bg-hover">
        <button
          type="button"
          class="flex h-[34px] w-full items-center gap-2.5 px-2.5 text-left disabled:opacity-45"
          aria-label={name}
          title={map.found ? map.path : t("start.gone", { path: map.path })}
          disabled={!shell.canOpen}
          onclick={() => open(map)}
        >
          <span class="shrink-0 {map.found ? 'text-muted' : 'text-faint'}"><Icon size={16} strokeWidth={1.75} /></span>
          <span class="min-w-0 flex-1 truncate {map.found ? 'font-medium text-normal' : 'text-faint'}">{name}</span>
          <!-- Of a long path the end says more, so what is cut is its start. -->
          <span
            dir="rtl"
            class="max-w-3/5 truncate font-mono text-[11px] leading-4 group-focus-within:mr-6 group-hover:mr-6 {map.found ? 'text-muted' : 'text-faint'}"
          >
            <bdi>{folder}</bdi>
          </span>
        </button>
        <button
          type="button"
          class="absolute top-[7px] right-1.5 rounded-ui p-[3px] text-muted opacity-0 group-hover:opacity-100 focus-visible:opacity-100 hover:text-normal"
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
    <p class="m-0 wrap-anywhere">{t("start.gone.text", { path: map.path })}</p>
    {#snippet actions()}
      <DialogButton onclick={() => (gone = null)}>{t("dialog.cancel")}</DialogButton>
      <DialogButton look="primary" onclick={() => forget(map)}>{t("start.gone.remove")}</DialogButton>
    {/snippet}
  </Dialog>
{/if}
