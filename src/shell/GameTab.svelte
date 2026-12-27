<script lang="ts">
/** The Warcraft III folder whose data the editor reads. */
import { DialogButton, t } from "../controls/index.ts";
import Row from "./Row.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const { game } = $derived(shell);
const state = $derived.by(() => {
  const next = game.state?.next;
  if (next) {
    const { error } = game.state ?? {};
    return error
      ? t("settings.data.nextFailed", { folder: next, error })
      : t("settings.data.nextLoading", { folder: next });
  }
  if (game.state?.error) return t("settings.data.failed", { error: game.state.error });
  return game.state?.loaded ? t("settings.data.loaded") : t("settings.data.loading");
});
</script>

<Row label={t("settings.data.folder")} value={game.state?.folder ?? t("settings.data.none")} mono />
{#if game.state?.game}<Row label={t("settings.data.game")} value={game.state.game} mono />{/if}
{#if game.view !== "missing"}<Row label={t("settings.data.state")} value={state} />{/if}
{#if game.problem}<p class="m-0 mt-1.5 text-warning">{game.problem}</p>{/if}
<div class="mt-3">
  <DialogButton onclick={game.choose}>{t("settings.data.change")}</DialogButton>
</div>
