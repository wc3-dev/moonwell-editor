<script lang="ts">
/** Asks whether to close a file with changes that are not saved. */
import type { AiEntryView } from "../bridge/index.ts";
import { Confirm, t } from "../controls/index.ts";
import { type AiEditor, fileOf } from "./editor.svelte.ts";

let { editor, entry }: { editor: AiEditor; entry: AiEntryView } = $props();

const cancel = () => {
  editor.here.closing = null;
};
</script>

<Confirm
  title={t("ai.closeTitle", { name: entry.name })}
  note={fileOf(entry.id)}
  action={t("ai.closeDo")}
  onconfirm={() => editor.files.close(entry, true)}
  oncancel={cancel}
>
  <p class="m-0">{t("ai.closeText")}</p>
</Confirm>
