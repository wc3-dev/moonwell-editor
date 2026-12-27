<script lang="ts">
/** Asks whether the AI of a file replaces the files that the map has at its path. */
import type { AiEntryView } from "../bridge/index.ts";
import { Confirm, t } from "../controls/index.ts";
import { type AiEditor, fileOf } from "./editor.svelte.ts";

let { editor, entry }: { editor: AiEditor; entry: AiEntryView } = $props();

const cancel = () => {
  editor.here.adding = null;
};
</script>

<Confirm
  title={t("ai.replaceTitle")}
  note={fileOf(entry.id)}
  action={t("ai.replaceDo")}
  onconfirm={() => editor.files.addToMap(entry, true)}
  oncancel={cancel}
>
  <p class="m-0">{t("ai.replaceText")}</p>
</Confirm>
