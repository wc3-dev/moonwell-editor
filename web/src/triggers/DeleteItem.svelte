<script lang="ts">
/** Asks whether to delete an item of the tree, and says which triggers that would take a value away from. */
import { Dialog, DialogButton, t } from "../controls/index.ts";
import Emptied from "./Emptied.svelte";
import type { Deleting, TriggerEditor } from "./editor.svelte.ts";

let { editor, item, emptied }: { editor: TriggerEditor } & Deleting = $props();

const close = () => {
  editor.here.deleting = null;
};
const text = $derived(
  item.kind === "category"
    ? t("triggers.deleteCategory", { name: item.name })
    : t("triggers.deleteItem", { name: item.name }),
);
</script>

<Dialog title={t("triggers.delete")} oncancel={close}>
  <p class="m-0">{text}</p>
  <Emptied names={emptied} />
  {#snippet actions()}
    <DialogButton onclick={close}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={() => void editor.delete(item)}>{t("triggers.delete")}</DialogButton>
  {/snippet}
</Dialog>
