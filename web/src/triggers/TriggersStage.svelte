<script lang="ts">
/**
 * The stage of the trigger editor: the cards of one category on a grid, the trigger that the user opened, or the map's own
 * script. What is selected in the contents shows on its category's grid.
 */
import { SvelteFlowProvider } from "@xyflow/svelte";
import { dialogOpen, PopMenu, t } from "../controls/index.ts";
import ChangeVariable from "./ChangeVariable.svelte";
import DeleteItem from "./DeleteItem.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import Grid from "./Grid.svelte";
import MapScript from "./MapScript.svelte";
import OpenTrigger from "./OpenTrigger.svelte";

let { editor }: { editor: TriggerEditor } = $props();

const { here, tree, catalog, opened, shown, variable } = $derived(editor);

/**
 * Esc lets go of the place that a function was asked for, unless a box or a dialog has its own use for it. The shelf, which it was
 * asked on, can be folded away by then.
 */
function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "Escape" || event.defaultPrevented || !here.goal || dialogOpen()) return;
  event.preventDefault();
  here.goal = null;
}
</script>

<svelte:window {onkeydown} />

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
    <div class="min-h-0 flex-1">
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
  </section>
{:else}
  <MapScript {editor} {tree} />
{/if}

<PopMenu label={t("triggers.menu")} bind:menu={here.menu} />
{#if here.deleting}<DeleteItem {editor} {...here.deleting} />{/if}
{#if variable.asks}<ChangeVariable {variable} asks={variable.asks} />{/if}
