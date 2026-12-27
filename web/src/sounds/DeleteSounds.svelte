<script lang="ts">
/** Asks whether to delete sounds that triggers use, and says which of those would miss a value. */
import { Confirm, Emptied, t } from "../controls/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";
import type { Deleting } from "./here.svelte.ts";

let { editor, sounds, uses }: { editor: SoundEditor } & Deleting = $props();

const users = $derived(uses.users.map(({ name }) => name).join(", "));
const text = $derived(
  sounds.length === 1
    ? t("sounds.deleteOne", { name: sounds[0]?.name ?? "", users })
    : t("sounds.deleteSeveral", { count: sounds.length, users }),
);
</script>

<Confirm
  title={t("sounds.deleteTitle")}
  action={t("sounds.delete")}
  onconfirm={() => editor.delete(sounds)}
  oncancel={editor.closeDialog}
>
  <p class="m-0">{text}</p>
  <Emptied names={uses.emptied} />
</Confirm>
