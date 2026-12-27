<script lang="ts">
/**
 * Many things to pick one of, side by side: a grid of their icons, or of what else shows them. Only the rows in view are drawn.
 * The arrow keys pick the one beside once the grid has the focus, and Home and End the first and the last.
 */
import Dices from "@lucide/svelte/icons/dices";
import type { Snippet } from "svelte";
import { LongList } from "../../controls/index.ts";
import { type Listing, Picture } from "../../lists/index.ts";

type Props = {
  label: string;
  items: readonly Listing[];
  /** The key of the one picked; "" for none. */
  picked: string;
  onpick: (key: string) => void;
  /** How wide and high each is, in pixels. */
  size?: number;
  /** What shows one, in place of its icon. */
  picture?: Snippet<[Listing]>;
};

let { label, items, picked, onpick, size = 42, picture }: Props = $props();

let width = $state(0);
// The scroll bar takes some of it.
const columns = $derived(Math.max(1, Math.floor((width - 8) / size)));
const rows = $derived(
  Array.from({ length: Math.ceil(items.length / columns) }, (_, row) =>
    items.slice(row * columns, (row + 1) * columns),
  ),
);
const at = $derived(items.findIndex(({ key }) => key === picked));

let list: LongList<Listing[]> | undefined = $state();

// One that was picked elsewhere, such as for more of what is on the map, comes into view.
$effect(() => {
  if (at >= 0) list?.show(Math.floor(at / columns));
});

function onkeydown(event: KeyboardEvent): void {
  if (event.altKey || event.ctrlKey) return;
  const steps: Record<string, number> = {
    ArrowLeft: -1,
    ArrowRight: 1,
    ArrowUp: -columns,
    ArrowDown: columns,
    Home: -items.length,
    End: items.length,
  };
  const by = steps[event.key];
  const next =
    by &&
    items[at < 0 && event.key !== "End" ? 0 : Math.min(Math.max(at + by, 0), items.length - 1)];
  if (!next) return;
  event.preventDefault();
  onpick(next.key);
}
</script>

<div class="flex min-h-[44px] flex-1 flex-col" bind:clientWidth={width}>
  <LongList
    {label}
    role="listbox"
    items={rows}
    keyOf={(row) => row[0]?.key ?? ""}
    rowHeight={size}
    bind:this={list}
    {onkeydown}
  >
    {#snippet row(cells)}
      <div class="flex" style:height="{size}px" role="presentation">
        {#each cells as item (item.key)}
          {@const { key, name, note, icon } = item}
          {@const on = key === picked}
          <button
            type="button"
            role="option"
            tabindex="-1"
            aria-selected={on}
            aria-label={name}
            class="grid shrink-0 place-items-center overflow-hidden rounded-ui border {on
              ? 'border-accent bg-accent-background text-accent-text'
              : 'border-transparent hover:bg-hover'}"
            style:width="{size}px"
            title={note ? `${name} (${note})` : name}
            onclick={() => {
              list?.focus();
              onpick(key);
            }}
          >
            {#if picture}{@render picture(item)}{:else if icon}<Picture path={icon} class="size-9" />{:else}<Dices size={22} />{/if}
          </button>
        {/each}
      </div>
    {/snippet}
  </LongList>
</div>
