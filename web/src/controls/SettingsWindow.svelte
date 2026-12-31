<script module lang="ts">
import type { Icon, SettingsTab } from "./subject.ts";

/** A part of the settings, in the menu of their window. */
export type SideEntry<Id extends string = string> = { id: Id; name: string; icon: Icon };
/** Some of them, under a heading or without one. */
export type SideGroup<Id extends string = string> = {
  name?: string;
  entries: readonly SideEntry<Id>[];
};
</script>

<script lang="ts">
/**
 * The window of the settings: a tab for the preferences and one for those of the map (mdlsvensson, 2026-12-31), each with a menu of
 * its parts at the left. It is as large whichever shows. The arrow keys go through the tabs and through the menu.
 */
import { Tabs } from "bits-ui";
import { onDestroy, untrack } from "svelte";
import Dialog from "./Dialog.svelte";
import { goByKey } from "./listKeys.ts";
import { passOn } from "./passOn.ts";
import { t } from "./text.ts";

type Props = {
  tabs: readonly SettingsTab[];
  /** The one that shows. */
  tab: SettingsTab;
  /** Shows another one, by its id. */
  ontab: (id: string) => void;
  oncancel: () => void;
};

let { tabs, tab, ontab, oncancel }: Props = $props();

let menu: HTMLDivElement | undefined = $state();
let pane: HTMLDivElement | undefined = $state();

const { groups, shown, fills = false } = $derived(tab);
const { component: Shown, props: own } = $derived(tab.view);
const entries = $derived(groups.flatMap(({ entries }) => entries));

// Each starts at its top.
$effect(() => {
  void shown;
  if (pane && !fills) pane.scrollTop = 0;
});

const all = untrack(() => tabs);
onDestroy(() => {
  for (const each of all) each.closed?.();
});

function pick(id: string): void {
  menu?.focus({ preventScroll: true });
  tab.show(id);
}

function onkeydown(event: KeyboardEvent): void {
  const at = entries.findIndex(({ id }) => id === shown);
  const to = goByKey(event, { at, count: entries.length });
  const entry = to === null ? undefined : entries[to];
  if (!entry) return;
  event.preventDefault();
  tab.show(entry.id);
}
</script>

{#snippet top()}
  <Tabs.Root value={tab.id} onValueChange={ontab}>
    <Tabs.List class="flex gap-0.5 bg-raised px-1" aria-label={t("settings.window")} onkeydowncapture={passOn}>
      {#each tabs as { id, name, ready } (id)}
        <Tabs.Trigger
          value={id}
          disabled={ready?.() === false}
          class="cursor-default px-2.5 py-1 {id === tab.id
            ? 'bg-panel text-normal'
            : 'text-muted enabled:hover:text-normal disabled:opacity-45'}"
        >
          {name}
        </Tabs.Trigger>
      {/each}
    </Tabs.List>
  </Tabs.Root>
{/snippet}

<!-- What scrolls in it has the focus as it opens, so that the arrow keys and Page Down scroll it, else the menu. -->
<Dialog
  title={t("settings.window")}
  {oncancel}
  {top}
  commands
  sided
  first={() => (fills ? menu : pane)}
>
  <div
    class="min-h-0 overflow-auto border-r border-line py-1 outline-none"
    role="listbox"
    aria-label={tab.name}
    tabindex="0"
    bind:this={menu}
    {onkeydown}
  >
    {#each groups as { name, entries }, at (at)}
      <div role="group" aria-label={name}>
        {#if name}
          <div class="flex h-[22px] items-center px-2.5 pt-1 font-semibold text-soft" role="presentation">{name}</div>
        {/if}
        {#each entries as { id, name: called, icon: Icon } (id)}
          {@const on = id === shown}
          <!-- svelte-ignore a11y_click_events_have_key_events (the list has the keys) -->
          <div
            class="flex h-[22px] items-center gap-1.5 pr-2.5 whitespace-nowrap {name ? 'pl-4' : 'pl-2.5'} {on
              ? 'bg-selection text-normal [&_*]:text-inherit'
              : 'text-soft hover:bg-hover'}"
            role="option"
            aria-selected={on}
            tabindex="-1"
            onclick={() => pick(id)}
            {@attach (row) => {
              if (on) row.scrollIntoView?.({ block: "nearest" });
            }}
          >
            <span class="shrink-0 text-muted"><Icon size={14} /></span>
            <span class="truncate">{called}</span>
          </div>
        {/each}
      </div>
    {/each}
  </div>
  <div
    class="min-h-0 min-w-0 outline-none {fills ? 'grid' : 'overflow-auto px-3 pt-1.5 pb-3'}"
    tabindex="-1"
    bind:this={pane}
  >
    {#key tab}<Shown {...own} />{/key}
  </div>
</Dialog>
