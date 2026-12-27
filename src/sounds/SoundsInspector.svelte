<script lang="ts">
/** The inspector of the sound editor: the values of the map's sounds that are chosen, or what the file chosen is. */
import Trash from "@lucide/svelte/icons/trash-2";
import { IconButton, nameWithKey, t } from "../controls/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";
import FileValues from "./FileValues.svelte";
import { lastOf } from "./files.ts";
import SoundValues from "./SoundValues.svelte";

let { editor }: { editor: SoundEditor } = $props();

const { sounds } = $derived(editor);
const paths = $derived(editor.files.chosen);
const title = $derived.by(() => {
  if (sounds.length > 1) return t("sounds.chosen", { count: sounds.length });
  if (paths.length > 1) return t("sounds.filesChosen", { count: paths.length });
  return sounds[0]?.name ?? lastOf(paths[0] ?? "");
});
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("sounds.inspector")}>
  {#if sounds.length > 0 || paths.length > 0}
    <div class="flex shrink-0 items-center gap-2 px-2.5 py-1">
      <span class="min-w-0 truncate font-semibold text-normal">{title}</span>
      {#if sounds.length > 0 && editor.editable}
        <IconButton
          name={t("sounds.deleteTitle")}
          title={nameWithKey(editor, t("sounds.deleteTitle"), "deleteObject")}
          icon={Trash}
          class="ml-auto rounded-ui p-[3px]"
          onclick={() => void editor.askDelete()}
        />
      {/if}
    </div>
    <div class="flex min-h-0 flex-1 flex-col gap-3 overflow-auto px-2.5 pb-2">
      {#if sounds.length > 0}
        <SoundValues {editor} {sounds} />
      {:else if paths.length === 1}
        <FileValues {editor} path={paths[0] ?? ""} />
      {/if}
    </div>
  {:else}
    <p class="mx-2.5 mt-1.5 text-muted">{t("sounds.pick")}</p>
  {/if}
</aside>
