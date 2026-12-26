<script lang="ts">
/** Asks whether to delete conditions that lines have. */
import { Dialog, DialogButton, t, tCount } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";

let { editor }: { editor: AiEditor } = $props();

const names = $derived(editor.lines.map((line) => editor.ai?.conditions[line]?.name).join(", "));
const cancel = () => {
  editor.here.deleting = false;
};
</script>

<Dialog title={t("ai.deleteCondition")} note={names} oncancel={cancel}>
  <p class="m-0">{tCount("ai.deleteConditionText", editor.usesOfChosen)}</p>
  {#snippet actions()}
    <DialogButton onclick={cancel}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="danger" onclick={() => editor.remove(true)}>{t("ai.delete")}</DialogButton>
  {/snippet}
</Dialog>
