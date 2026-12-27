<script lang="ts">
/** The toolbar of the trigger editor: what makes a new item of the map's, and a new function of the trigger selected. */
import MapIcon from "@lucide/svelte/icons/map";
import type { FunctionKind } from "../bridge/index.ts";
import { IconButton, nameWithKey, t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { functionIcons } from "./looks.ts";
import { addCommands, addsName, newItems } from "./menus.ts";

let { editor }: { editor: TriggerEditor } = $props();

const { functions, readOnly, trigger } = $derived(editor);

const look = { size: 16, class: "rounded-ui p-1" };

function add(kind: FunctionKind): void {
  if (trigger) functions.askNew(trigger.id, kind);
}
</script>

<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("triggers.newItems")} bind:this={editor.makers}>
  {#each newItems as { kind, name, icon, command } (kind)}
    <IconButton
      {...look}
      {name}
      title={nameWithKey(editor, name, command)}
      {icon}
      disabled={readOnly}
      onclick={() => void editor.items.add(kind)}
    />
  {/each}
</div>
<span class="mx-1 h-4 w-px shrink-0 bg-line" aria-hidden="true"></span>
<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("triggers.newFunctions")}>
  {#each functionIcons as [kind, icon] (kind)}
    <IconButton
      {...look}
      name={t("triggers.toSelected", { adds: addsName(kind) })}
      title={nameWithKey(editor, t("triggers.toSelected", { adds: addsName(kind) }), addCommands[kind])}
      {icon}
      disabled={readOnly || trigger === null}
      onclick={() => add(kind)}
    />
  {/each}
</div>
{#if editor.map.canShow}
  <IconButton
    {...look}
    class="ml-auto {look.class}"
    name={t("triggers.map.show")}
    title={nameWithKey(editor, t("triggers.map.show"), "triggersMap")}
    icon={MapIcon}
    pressed={editor.map.stays}
    onclick={editor.map.toggle}
  />
{/if}
