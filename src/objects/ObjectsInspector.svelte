<script lang="ts">
/** The inspector of the object editor: the object picked as the game shows it, and what it has to do with others. */
import Trash from "@lucide/svelte/icons/trash-2";
import { IconButton, nameWithKey, type Shell, t } from "../controls/index.ts";
import { Inspector, InspectorHead } from "../values/index.ts";
import type { ObjectEditor } from "./editor.svelte.ts";
import ObjectSections from "./ObjectSections.svelte";

let { editor, shell }: { editor: ObjectEditor; shell: Pick<Shell, "keyOf"> } = $props();

const { actions, object } = $derived(editor);
</script>

<Inspector label={t("objects.inspector")}>
  {#snippet head()}
    {#if object}
      <InspectorHead title={object.name} note={object.id}>
        {#if object.readOnly === null && object.baseId !== null}
          <IconButton
            name={t("details.delete")}
            title={nameWithKey(shell, t("details.deleteMore"), "deleteObject")}
            icon={Trash}
            onclick={actions.askDelete}
          />
        {/if}
      </InspectorHead>
    {/if}
  {/snippet}
  {#if object}
    <ObjectSections {editor} {object} bind:level={editor.level} />
  {:else}
    <p class="mx-2 mt-1.5 text-muted">{t("objects.pick")}</p>
  {/if}
</Inspector>
