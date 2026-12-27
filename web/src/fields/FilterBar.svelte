<script lang="ts">
/**
 * What narrows an object's fields (mdlsvensson, 2026-11-01): a text in their name, id or value, only what the map changes, and
 * by category, each of which shows until its eye is clicked (mdlsvensson, 2026-11-02).
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import Eye from "@lucide/svelte/icons/eye";
import EyeOff from "@lucide/svelte/icons/eye-off";
import ListFilter from "@lucide/svelte/icons/list-filter";
import PencilLine from "@lucide/svelte/icons/pencil-line";
import X from "@lucide/svelte/icons/x";
import { IconButton, Popover, t, tCount } from "../controls/index.ts";
import type { FieldPanel } from "./panel.svelte.ts";

let { panel }: { panel: FieldPanel } = $props();

let button = $state<HTMLButtonElement>();
let open = $state(false);
let list = $state<HTMLElement>();

function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "Escape" || !panel.filter) return;
  event.stopPropagation();
  panel.filter = "";
}

const categories = $derived(
  panel.hiddenCount === 0
    ? t("fields.allCategories")
    : tCount("fields.hiddenCategories", panel.hiddenCount),
);
</script>

<div class="flex min-w-0 flex-1 items-center gap-1">
  <input
    class="w-full min-w-0 flex-1 rounded-ui border border-transparent bg-field px-2 py-px text-normal outline-none focus:border-accent"
    placeholder={t("fields.filterPlaceholder")}
    aria-label={t("fields.filter")}
    spellcheck="false"
    bind:this={panel.filterBox}
    bind:value={panel.filter}
    {onkeydown}
  />
  <IconButton
    name={t("fields.changedOnly")}
    icon={PencilLine}
    pressed={panel.changedOnly}
    onclick={() => (panel.changedOnly = !panel.changedOnly)}
  />
  <button
    type="button"
    class="dropdown flex h-[22px] shrink-0 cursor-pointer items-center gap-1 rounded-ui border border-transparent bg-field px-1.5 text-soft hover:border-muted"
    title={categories}
    aria-label={categories}
    aria-haspopup="dialog"
    aria-expanded={open}
    bind:this={button}
    onclick={() => (open = !open)}
  >
    <!-- A small window leaves the room to the filter. -->
    <ListFilter size={14} class="min-[1041px]:hidden {panel.hiddenCount > 0 ? 'text-accent-text' : ''}" />
    <span class="max-[1040px]:hidden">{categories}</span>
    <ChevronDown size={12} class="text-faint" />
  </button>
  <!-- It always has its room, so that the buttons before it stay under the mouse. -->
  <IconButton
    name={t("fields.clearFilters")}
    icon={X}
    class="rounded-ui p-[3px] {panel.narrowed ? '' : 'invisible'}"
    onclick={panel.clearFilters}
  />
</div>

{#if open && button}
  <Popover
    label={t("fields.categories")}
    anchor={button}
    dropdown
    first={() => list?.querySelector("button")}
    onclose={() => (open = false)}
  >
    <div class="flex min-w-40 flex-col" bind:this={list}>
      {#each panel.everyCategory as { key, name } (key)}
        {@const hidden = panel.isHidden(key)}
        <button
          type="button"
          class="flex items-center gap-2 rounded-ui px-1 py-0.5 text-left hover:bg-hover {hidden ? 'opacity-50' : ''}"
          aria-pressed={!hidden}
          onclick={() => panel.switchHidden(key)}
        >
          {#if hidden}<EyeOff size={13} />{:else}<Eye size={13} />{/if}
          {name}
        </button>
      {/each}
    </div>
  </Popover>
{/if}
