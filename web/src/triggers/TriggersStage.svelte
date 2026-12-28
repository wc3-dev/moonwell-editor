<script lang="ts">
/**
 * The stage of the trigger editor: what is selected in the contents, over the whole of it (mdlsvensson, 2026-12-28). A trigger has
 * its lines there, a category what is in it.
 */
import { untrack } from "svelte";
import { PopMenu, t } from "../controls/index.ts";
import CategoryItems from "./CategoryItems.svelte";
import ChangeVariable from "./ChangeVariable.svelte";
import DeleteItem from "./DeleteItem.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import MapPanel from "./MapPanel.svelte";
import MapScript from "./MapScript.svelte";
import OpenItem from "./OpenItem.svelte";
import OpenTrigger from "./OpenTrigger.svelte";

let { editor }: { editor: TriggerEditor } = $props();

const { here, item, tree, catalog, opened, variable } = $derived(editor);
/** What it shows: until the core has sent what is selected, it is the one before. */
const shown = $derived(item?.kind === "category" ? item : editor.itemOf(opened?.id ?? -1));

let stage: HTMLElement | undefined = $state();

// Nobody went to what shows once the item selected has gone, and it is a place all the same.
$effect(() => {
  if (editor.hasFallenBack) untrack(() => editor.visit());
});
</script>

{#if editor.problem}
  <div class="rounded-ui bg-panel p-4"><p class="m-0 text-warning">{editor.problem}</p></div>
{:else if tree && catalog && item?.kind === "root"}
  <MapScript {editor} {tree} />
{:else if tree && catalog && shown}
  <section
    class="flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui"
    aria-label={shown.name}
    onpointerdown={() => (here.zone = "stage")}
    onfocusin={() => (here.zone = "stage")}
  >
    {#if tree.problem}
      <p class="m-0 bg-panel px-3 py-1 text-warning">{tree.problem}</p>
    {/if}
    <div class="relative flex min-h-0 flex-1" bind:this={stage}>
      <div class="min-w-0 flex-1">
        {#key shown.id}
          {#if !opened}
            <CategoryItems {editor} item={shown} />
          {:else if opened.kind === "trigger" && opened.trigger}
            <OpenTrigger {editor} item={shown} trigger={opened.trigger} />
          {:else}
            <OpenItem {editor} {catalog} item={shown} card={opened} />
          {/if}
        {/key}
      </div>
      <MapPanel {editor} {stage} />
    </div>
  </section>
{:else}
  <div class="rounded-ui bg-panel p-4"><p class="m-0 text-muted">{t("triggers.loading")}</p></div>
{/if}

<PopMenu label={t("triggers.menu")} bind:menu={here.menu} />
{#if here.deleting}<DeleteItem {editor} {...here.deleting} />{/if}
{#if variable.asks}<ChangeVariable {variable} asks={variable.asks} />{/if}
