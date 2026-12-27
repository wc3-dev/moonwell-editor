<script lang="ts">
/** Asks whether to delete an item of the tree, and says which triggers that would take a value away from. */
import { Confirm, Emptied, t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import type { Deleting } from "./here.svelte.ts";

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

<Confirm
  title={t("triggers.delete")}
  action={t("triggers.delete")}
  onconfirm={() => editor.items.delete(item)}
  oncancel={close}
>
  <p class="m-0">{text}</p>
  <Emptied names={emptied} />
</Confirm>
