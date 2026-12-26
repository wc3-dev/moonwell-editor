<script lang="ts">
/** Asks whether to delete sounds that triggers use, and says which of those would miss a value. */
import { Dialog, DialogButton, Emptied, t } from "../controls/index.ts";
import type { Deleting, SoundEditor } from "./editor.svelte.ts";

let { editor, sounds, uses }: { editor: SoundEditor } & Deleting = $props();

const users = $derived(uses.users.map(({ name }) => name).join(", "));
const text = $derived(
  sounds.length === 1
    ? t("sounds.deleteOne", { name: sounds[0]?.name ?? "", users })
    : t("sounds.deleteSeveral", { count: sounds.length, users }),
);
</script>

<Dialog title={t("sounds.deleteTitle")} oncancel={editor.closeDialog}>
  <p class="m-0">{text}</p>
  <Emptied names={uses.emptied} />
  {#snippet actions()}
    <DialogButton onclick={editor.closeDialog}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={() => void editor.delete(sounds)}>{t("sounds.delete")}</DialogButton>
  {/snippet}
</Dialog>
