<script lang="ts">
/** Asks whether to take an AI from the map whose script something starts. */
import type { AiEntryView } from "../bridge/index.ts";
import { Dialog, DialogButton, t } from "../controls/index.ts";
import { type AiEditor, fileOf } from "./editor.svelte.ts";

let { editor, entry, starters }: { editor: AiEditor; entry: AiEntryView; starters: string[] } =
  $props();

const cancel = () => {
  editor.here.removing = null;
};
</script>

<Dialog title={t("ai.removeTitle", { name: entry.name })} note={fileOf(entry.id)} oncancel={cancel}>
  <p class="m-0">{t("ai.removeText", { starters: starters.join(", ") })}</p>
  {#snippet actions()}
    <DialogButton onclick={cancel}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={() => editor.removeFromMap(entry, true)}>{t("ai.removeDo")}</DialogButton>
  {/snippet}
</Dialog>
