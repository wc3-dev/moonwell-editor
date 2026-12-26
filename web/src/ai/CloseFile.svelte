<script lang="ts">
/** Asks whether to close a file with changes that are not saved. */
import type { AiEntryView } from "../bridge/index.ts";
import { Dialog, DialogButton, t } from "../controls/index.ts";
import { type AiEditor, fileOf } from "./editor.svelte.ts";

let { editor, entry }: { editor: AiEditor; entry: AiEntryView } = $props();

const cancel = () => {
  editor.here.closing = null;
};
</script>

<Dialog title={t("ai.closeTitle", { name: entry.name })} note={fileOf(entry.id)} oncancel={cancel}>
  <p class="m-0">{t("ai.closeText")}</p>
  {#snippet actions()}
    <DialogButton onclick={cancel}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={() => editor.close(entry, true)}>{t("ai.closeDo")}</DialogButton>
  {/snippet}
</Dialog>
