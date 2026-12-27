<script lang="ts">
/** The stage of the object editor: the fields of the object picked, and what is asked of whole objects. */
import { t } from "../controls/index.ts";
import { TooltipEditor } from "../tooltips/index.ts";
import DeleteObject from "./DeleteObject.svelte";
import Details from "./Details.svelte";
import type { ObjectEditor } from "./editor.svelte.ts";
import NewObject from "./NewObject.svelte";

let { editor }: { editor: ObjectEditor } = $props();

const { actions } = $derived(editor);
const { making, deleting, tooltip } = $derived(actions.dialog);

const enter = () => {
  editor.zone = "fields";
};
</script>

<section
  class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel"
  aria-label={t("objects.details")}
  onpointerdown={enter}
  onfocusin={enter}
>
  {#if editor.problem}
    <p class="mx-2 mt-1.5 text-warning">{editor.problem}</p>
  {:else if editor.object}
    <Details {editor} object={editor.object} />
  {:else}
    <p class="mx-2 mt-1.5 text-muted">{t("objects.pick")}</p>
  {/if}
</section>

{#if making}
  <NewObject {actions} {making} />
{:else if deleting}
  <DeleteObject {actions} object={deleting} />
{:else if tooltip}
  {@const object = editor.seen(tooltip.kind, tooltip.id)}
  {#if object}
    {#key `${tooltip.kind}:${tooltip.id}`}
      <TooltipEditor
        {object}
        bind:level={editor.level}
        abilityOf={(id) => editor.seen("ability", id)}
        set={(values) => editor.setOf(tooltip, values)}
        onclose={actions.closeDialog}
      />
    {/key}
  {/if}
{/if}
