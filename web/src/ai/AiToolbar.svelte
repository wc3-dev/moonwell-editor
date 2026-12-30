<script lang="ts">
/** The toolbar of the AI editor: a new AI, one from a file, and what is done with the one that shows. */
import { type Icon, IconButton, icons, Menu, nameWithKey, t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { newMenu } from "./menus.ts";

let { editor }: { editor: AiEditor } = $props();

const { ai, files } = $derived(editor);

const look = { size: 16, class: "rounded-ui p-1" };
let newButton: HTMLButtonElement | undefined = $state();
let choosing = $state(false);
</script>

{#snippet button(name: string, command: string, icon: Icon, run: () => unknown, disabled = false)}
  <IconButton
    {...look}
    {name}
    title={nameWithKey(editor, name, command)}
    {icon}
    {disabled}
    onclick={() => void run()}
  />
{/snippet}

<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("ai.contents")}>
  <IconButton
    {...look}
    name={t("ai.new")}
    icon={icons.filePlus}
    open={choosing}
    bind:element={newButton}
    onclick={() => (choosing = !choosing)}
  />
  {@render button(t("ai.open"), "openAi", icons.folderOpen, files.open)}
  {@render button(t("ai.add.map"), "addAi", icons.mapPlus, () => files.addToMap(), !files.isBeside)}
  {@render button(t("ai.copy"), "copyAi", icons.saveCopy, files.copy, ai === null)}
  {@render button(t("ai.export"), "exportAi", icons.fileOutput, files.exportScript, ai === null)}
</div>

{#if choosing && newButton}
  <Menu
    label={t("ai.new")}
    items={newMenu(editor)}
    at={newButton}
    onclose={() => (choosing = false)}
  />
{/if}
