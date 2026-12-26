<script lang="ts" module>
/** Something in a list, by its name. */
export type Listing = {
  key: string;
  name: string;
  /** What stands small after it, such as its id. */
  note?: string;
  /** The path of its icon. */
  icon?: string;
};
</script>

<script lang="ts">
/** A list of things by their names, one of which is picked: with a click, or the arrow keys once the list has the focus. */
import type { Snippet } from "svelte";
import { LongList } from "../controls/index.ts";
import Picture from "./Picture.svelte";

type Props = {
  label: string;
  items: readonly Listing[];
  /** The key of the one picked; "" for none. */
  picked: string;
  onpick: (key: string) => void;
  /** A double click on one. */
  onopen?: (key: string) => void;
  /** The class of the names' colour. */
  color?: string;
  /** What shows the icon of one, by its path, in place of the picture itself. */
  picture?: Snippet<[path: string]>;
};

let { label, items, picked, onpick, onopen, color = "", picture }: Props = $props();

const rowHeight = 22;
let list: LongList<Listing> | undefined = $state();
const at = $derived(items.findIndex(({ key }) => key === picked));

// One that was picked elsewhere, such as on the map, comes into view.
$effect(() => list?.show(at));

function onkeydown(event: KeyboardEvent): void {
  const by = { ArrowDown: 1, ArrowUp: -1 }[event.key];
  const next = by && items[Math.min(Math.max(at + by, 0), items.length - 1)];
  if (!next) return;
  event.preventDefault();
  onpick(next.key);
}
</script>

<LongList
  {label}
  role="listbox"
  {items}
  keyOf={({ key }) => key}
  {rowHeight}
  class="min-h-[132px] flex-1"
  bind:this={list}
  {onkeydown}
>
  {#snippet row({ key, name, note, icon })}
    <button
      type="button"
      role="option"
      tabindex="-1"
      aria-selected={key === picked}
      class="flex w-full items-center gap-1.5 rounded-ui px-1.5 text-left {key === picked
        ? 'bg-selection text-normal'
        : `${color} hover:bg-hover`}"
      style:height="{rowHeight}px"
      title={name}
      onclick={() => {
        list?.focus();
        onpick(key);
      }}
      ondblclick={() => onopen?.(key)}
    >
      {#if icon}{#if picture}{@render picture(icon)}{:else}<Picture path={icon} class="size-4" />{/if}{/if}
      <span class="min-w-0 flex-1 truncate">{name}</span>
      {#if note}<span class="font-mono text-mono text-faint">{note}</span>{/if}
    </button>
  {/snippet}
</LongList>
