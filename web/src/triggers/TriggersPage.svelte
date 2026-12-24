<script lang="ts">
/**
 * The trigger editor: the map's categories, triggers, comments and variables in a tree, and beside it the cards of one
 * category on a grid, or the map's own script. What is selected in the tree shows on its category's grid.
 */
import { SvelteFlowProvider } from "@xyflow/svelte";
import { Menu, t } from "../controls/index.ts";
import DeleteItem from "./DeleteItem.svelte";
import type { TriggerEditor } from "./editor.svelte.ts";
import FunctionDialog from "./FunctionDialog.svelte";
import { parameterAt } from "./functions.ts";
import Grid from "./Grid.svelte";
import MapScript from "./MapScript.svelte";
import ParameterDialog from "./ParameterDialog.svelte";
import Tree from "./Tree.svelte";
import VariableDialog from "./VariableDialog.svelte";

let { editor }: { editor: TriggerEditor } = $props();

const { here, tree, catalog, shown, functions, closeDialog } = $derived(editor);
const { adding, changing, parameters, deleting } = $derived(here.dialog);
const variable = $derived(editor.cardOf(here.dialog.variable ?? -1)?.variable);

/**
 * The innermost parameter that is open. An undo can take away the function that it was one of. One that was just opened
 * shows once it is known what it can be set to, and the one around it until then.
 */
const parameter = $derived.by(() => {
  const trigger = editor.triggerOf(parameters?.trigger ?? -1);
  if (!trigger || !parameters) return null;
  const open = parameters.paths
    .flatMap((path) => parameterAt(trigger, path) ?? [])
    .findLast(({ path }) => editor.knowsChoices(trigger.id, path));
  return open ? { trigger: trigger.id, parameter: open } : null;
});
</script>

<main class="grid h-full min-h-0 grid-cols-[320px_1fr] max-[1100px]:grid-cols-[250px_1fr]">
  <Tree {editor} />
  {#if editor.problem}
    <div class="rounded-ui bg-panel p-4"><p class="m-0 text-warning">{editor.problem}</p></div>
  {:else if !tree || !catalog || (editor.category !== null && !shown)}
    <div class="rounded-ui bg-panel p-4"><p class="m-0 text-muted">{t("triggers.loading")}</p></div>
  {:else if shown}
    <section
      class="flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui"
      aria-label={t("triggers.cards")}
      onpointerdown={() => (here.zone = "grid")}
      onfocusin={() => (here.zone = "grid")}
    >
      {#if tree.problem}
        <p class="m-0 bg-panel px-3 py-1 text-warning">{tree.problem}</p>
      {/if}
      <div class="min-h-0 flex-1">
        {#key shown.category}
          <SvelteFlowProvider>
            <Grid {editor} category={shown.category} cards={shown.cards} />
          </SvelteFlowProvider>
        {/key}
      </div>
    </section>
  {:else}
    <MapScript {editor} {tree} />
  {/if}
</main>

{#if here.menu}
  {#key here.menu}
    <Menu label={t("triggers.menu")} {...here.menu} onclose={() => (here.menu = null)} />
  {/key}
{/if}
{#if deleting}
  <DeleteItem {editor} item={deleting} />
{:else if catalog && adding}
  <FunctionDialog {catalog} kind={adding.kind} onpick={functions.picked} oncancel={closeDialog} />
{:else if catalog && changing}
  {@const { kind, name } = changing.function}
  <FunctionDialog {catalog} {kind} current={name} onpick={functions.picked} oncancel={closeDialog} />
{:else if parameter}
  {#key parameter.parameter.path}
    <ParameterDialog {editor} {...parameter} />
  {/key}
{:else if catalog && variable}
  <VariableDialog {editor} {catalog} {variable} />
{/if}
