<script lang="ts">
/** The toolbar of the AI editor: a new AI, one from a file, and what is done to the lines selected. */
import ArrowDown from "@lucide/svelte/icons/arrow-down";
import ArrowUp from "@lucide/svelte/icons/arrow-up";
import CopyPlus from "@lucide/svelte/icons/copy-plus";
import FileCode from "@lucide/svelte/icons/file-code";
import FilePlus from "@lucide/svelte/icons/file-plus";
import FolderOpen from "@lucide/svelte/icons/folder-open";
import MapPlus from "@lucide/svelte/icons/map-plus";
import SaveAll from "@lucide/svelte/icons/save-all";
import Trash2 from "@lucide/svelte/icons/trash-2";
import { type Icon, IconButton, Menu, nameWithKey, t } from "../controls/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { newMenu } from "./menus.ts";

let { editor }: { editor: AiEditor } = $props();

const { ai, files, lines, place } = $derived(editor);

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
    icon={FilePlus}
    open={choosing}
    bind:element={newButton}
    onclick={() => (choosing = !choosing)}
  />
  {@render button(t("ai.open"), "openAi", FolderOpen, files.open)}
  {@render button(t("ai.add.map"), "addAi", MapPlus, () => files.addToMap(), !files.isBeside)}
  {@render button(t("ai.copy"), "copyAi", SaveAll, files.copy, ai === null)}
  {@render button(t("ai.export"), "exportAi", FileCode, files.exportScript, ai === null)}
</div>
<span class="mx-1 h-4 w-px shrink-0 bg-line" aria-hidden="true"></span>
<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("ai.stage")}>
  {@render button(t("ai.moveUp"), "lineUp", ArrowUp, () => lines.moveBy(-1), !lines.canMove(-1))}
  {@render button(t("ai.moveDown"), "lineDown", ArrowDown, () => lines.moveBy(1), !lines.canMove(1))}
  {@render button(t("ai.duplicate"), "duplicateLine", CopyPlus, lines.duplicate, !place || lines.chosen.length === 0)}
  {@render button(t("ai.delete"), "deleteObject", Trash2, lines.remove, !place || lines.chosen.length === 0)}
</div>

{#if choosing && newButton}
  <Menu
    label={t("ai.new")}
    items={newMenu(editor)}
    at={newButton}
    onclose={() => (choosing = false)}
  />
{/if}
