<script module lang="ts">
import type { Icon } from "./subject.ts";

/** Something that a dialog with a side menu shows. */
export type SideEntry<Id extends string = string> = { id: Id; name: string; icon: Icon };
/** Some of them, under a heading or without one. */
export type SideGroup<Id extends string = string> = {
  name?: string;
  entries: readonly SideEntry<Id>[];
};
</script>

<script lang="ts" generics="Id extends string">
/**
 * A dialog of several parts, with a menu of them at its left (mdlsvensson, 2026-12-31): the map's settings and the preferences. It
 * is as large whichever shows. The arrow keys go through the menu.
 */
import type { Snippet } from "svelte";
import Dialog from "./Dialog.svelte";
import { goByKey } from "./listKeys.ts";

type Props = {
  title: string;
  groups: readonly SideGroup<Id>[];
  /** The one that shows. */
  shown: Id;
  onshow: (id: Id) => void;
  oncancel: () => void;
  /** Whether what it shows fills it and scrolls by itself. */
  fills?: boolean;
  /** Whether the editor's commands run while it is open (`Subject.inDialog`). */
  commands?: boolean;
  children: Snippet;
};

let {
  title,
  groups,
  shown,
  onshow,
  oncancel,
  fills = false,
  commands = false,
  children,
}: Props = $props();

let menu: HTMLDivElement | undefined = $state();
let pane: HTMLDivElement | undefined = $state();

const entries = $derived(groups.flatMap(({ entries }) => entries));

// Each starts at its top.
$effect(() => {
  void shown;
  if (pane && !fills) pane.scrollTop = 0;
});

function pick(id: Id): void {
  menu?.focus({ preventScroll: true });
  onshow(id);
}

function onkeydown(event: KeyboardEvent): void {
  const at = entries.findIndex(({ id }) => id === shown);
  const to = goByKey(event, { at, count: entries.length });
  const entry = to === null ? undefined : entries[to];
  if (!entry) return;
  event.preventDefault();
  onshow(entry.id);
}
</script>

<!-- What scrolls in it has the focus as it opens, so that the arrow keys and Page Down scroll it, else the menu. -->
<Dialog {title} {oncancel} {commands} sided={fills ? "large" : "small"} first={() => (fills ? menu : pane)}>
  <div
    class="min-h-0 overflow-auto border-r border-line py-1 outline-none"
    role="listbox"
    aria-label={title}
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
    {@render children()}
  </div>
</Dialog>
