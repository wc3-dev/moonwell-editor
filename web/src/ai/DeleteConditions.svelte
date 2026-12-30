<script lang="ts">
/** Asks whether to delete conditions that lines have. */
import { Confirm, t, tCount } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";

let { editor }: { editor: AiEditor } = $props();

const names = $derived(
  editor.lines.chosen.map((line) => editor.ai?.conditions[line]?.name).join(", "),
);
const cancel = () => {
  editor.here.deleting = false;
};
</script>

<Confirm
  title={t("ai.deleteCondition")}
  note={names}
  action={t("ai.delete")}
  onconfirm={() => editor.lines.remove(true)}
  oncancel={cancel}
>
  <p class="m-0">{tCount("ai.deleteConditionText", editor.lines.usesOfChosen)}</p>
</Confirm>
