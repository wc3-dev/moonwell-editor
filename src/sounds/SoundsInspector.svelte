<script lang="ts">
/** The inspector of the sound editor: the values of the map's sounds that are chosen, or what the file chosen is. */
import { IconButton, icons, nameWithKey, t } from "../controls/index.ts";
import { Inspector, InspectorHead } from "../values/index.ts";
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

<Inspector label={t("sounds.inspector")}>
  {#snippet head()}
    {#if sounds.length > 0 || paths.length > 0}
      <InspectorHead {title}>
        {#if sounds.length > 0 && editor.editable}
          <IconButton
            name={t("sounds.deleteTitle")}
            title={nameWithKey(editor, t("sounds.deleteTitle"), "deleteObject")}
            icon={icons.trash}
            onclick={() => void editor.askDelete()}
          />
        {/if}
      </InspectorHead>
    {/if}
  {/snippet}
  {#if sounds.length > 0}
    <SoundValues {editor} {sounds} />
  {:else if paths.length === 1}
    <FileValues {editor} path={paths[0] ?? ""} />
  {:else if paths.length === 0}
    <p class="mx-2 mt-1.5 text-muted">{t("sounds.pick")}</p>
  {/if}
</Inspector>
