<script lang="ts">
/**
 * The stage of the trigger editor: the cards of one category on a grid, the trigger that the user opened, or the map's own
 * script. What is selected in the contents shows on its category's grid.
 */
import { SvelteFlowProvider } from "@xyflow/svelte";
import { untrack } from "svelte";
import { PopMenu, t } from "../controls/index.ts";
import ChangeVariable from "./ChangeVariable.svelte";
import DeleteItem from "./DeleteItem.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import Grid from "./Grid.svelte";
import MapPanel from "./MapPanel.svelte";
import MapScript from "./MapScript.svelte";
import OpenTrigger from "./OpenTrigger.svelte";

let { editor }: { editor: TriggerEditor } = $props();

const { here, tree, catalog, opened, shown, variable } = $derived(editor);

let stage: HTMLElement | undefined = $state();

// Nobody went to what shows once the item selected has gone, and it is a place all the same.
$effect(() => {
  if (editor.hasFallenBack) untrack(() => editor.visit());
});
</script>

{#if editor.problem}
  <div class="rounded-ui bg-panel p-4"><p class="m-0 text-warning">{editor.problem}</p></div>
{:else if !tree || !catalog || (editor.category !== null && !shown)}
  <div class="rounded-ui bg-panel p-4"><p class="m-0 text-muted">{t("triggers.loading")}</p></div>
{:else if shown}
  <section
    class="flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui"
    aria-label={opened?.name ?? t("triggers.cards")}
    onpointerdown={() => (here.zone = "grid")}
    onfocusin={() => (here.zone = "grid")}
  >
    {#if tree.problem}
      <p class="m-0 bg-panel px-3 py-1 text-warning">{tree.problem}</p>
    {/if}
    <div class="relative flex min-h-0 flex-1" bind:this={stage}>
      <div class="min-w-0 flex-1">
        {#if opened}
          {#key opened.id}<OpenTrigger {editor} trigger={opened} />{/key}
        {:else}
          {#key shown.category}
            <SvelteFlowProvider>
              <Grid {editor} category={shown.category} cards={shown.cards} />
            </SvelteFlowProvider>
          {/key}
        {/if}
      </div>
      <MapPanel {editor} {stage} />
    </div>
  </section>
{:else}
  <MapScript {editor} {tree} />
{/if}

<PopMenu label={t("triggers.menu")} bind:menu={here.menu} />
{#if here.deleting}<DeleteItem {editor} {...here.deleting} />{/if}
{#if variable.asks}<ChangeVariable {variable} asks={variable.asks} />{/if}
