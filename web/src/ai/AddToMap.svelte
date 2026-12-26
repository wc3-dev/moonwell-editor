<script lang="ts">
/** Asks whether the AI of a file replaces the files that the map has at its path. */
import type { AiEntryView } from "../bridge/index.ts";
import { Dialog, DialogButton, t } from "../controls/index.ts";
import { type AiEditor, fileOf } from "./editor.svelte.ts";

let { editor, entry }: { editor: AiEditor; entry: AiEntryView } = $props();

const cancel = () => {
  editor.here.adding = null;
};
</script>

<Dialog title={t("ai.replaceTitle")} note={fileOf(entry.id)} oncancel={cancel}>
  <p class="m-0">{t("ai.replaceText")}</p>
  {#snippet actions()}
    <DialogButton onclick={cancel}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={() => editor.addToMap(entry, true)}>{t("ai.replaceDo")}</DialogButton>
  {/snippet}
</Dialog>
