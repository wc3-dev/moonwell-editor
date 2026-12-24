<script lang="ts">
/** Asks whether to delete an object of the map's own. */
import { Dialog, DialogButton, t } from "../controls/index.ts";
import type { ObjectActions } from "./actions.svelte.ts";

type Props = { actions: ObjectActions; object: NonNullable<ObjectActions["dialog"]["deleting"]> };

let { actions, object }: Props = $props();

const { closeDialog } = $derived(actions);
const remove = () => actions.delete(object);
</script>

<Dialog title={t("deleteObject.title", { name: object.name })} note={object.id} oncancel={closeDialog}>
  <p class="m-0">{t("deleteObject.text")}</p>
  {#snippet actions()}
    <DialogButton onclick={closeDialog}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={remove}>{t("deleteObject.delete")}</DialogButton>
  {/snippet}
</Dialog>
