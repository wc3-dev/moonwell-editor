<script lang="ts">
/** The inspector of the object editor: the object picked as the game shows it, and what it has to do with others. */
import Trash from "@lucide/svelte/icons/trash-2";
import { IconButton, nameWithKey, type Shell, t } from "../controls/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";
import ObjectSections from "./ObjectSections.svelte";

let { editor, shell }: { editor: ObjectEditor; shell: Pick<Shell, "keyOf"> } = $props();

const { actions, object } = $derived(editor);
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("objects.inspector")}>
  {#if object}
    <div class="flex shrink-0 items-center gap-2 px-2 py-1">
      <span class="min-w-0 truncate font-semibold text-normal">{object.name}</span>
      <span class="font-mono text-mono text-faint">{object.id}</span>
      {#if object.readOnly === null && object.baseId !== null}
        <IconButton
          name={t("details.delete")}
          title={nameWithKey(shell, t("details.deleteMore"), "deleteObject")}
          icon={Trash}
          class="ml-auto rounded-ui p-[3px]"
          onclick={actions.askDelete}
        />
      {/if}
    </div>
    <!-- The scroll bar has its room always: the model is as wide as the panel, and shook as the bar came and went. -->
    <div class="min-h-0 flex-1 overflow-auto px-1.5 pb-1.5 [scrollbar-gutter:stable]">
      <ObjectSections {editor} {object} bind:level={editor.level} />
    </div>
  {:else}
    <p class="mx-2 mt-1.5 text-muted">{t("objects.pick")}</p>
  {/if}
</aside>
