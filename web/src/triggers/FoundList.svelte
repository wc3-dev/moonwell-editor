<script lang="ts" generics="Item extends Listing">
/**
 * A box to type in over a list of what that finds. The arrow keys go along the list from the box, and Enter takes the one they
 * are on. A click leaves the cursor in the box.
 */
import type { Snippet } from "svelte";
import type { Attachment } from "svelte/attachments";
import { boxLook, LongList } from "../controls/index.ts";
import { type Listing, Picture } from "../lists/index.ts";

type Props = {
  /** The list's name. */
  label: string;
  /** What the box is for. */
  finds: string;
  text: string;
  /** What is found, in its order. */
  items: readonly Item[];
  /** The key of the one that the arrow keys are on; the first without one that is found. */
  at: string;
  /** The key of the one that shows as chosen: without it, the one that the arrow keys are on. */
  chosen?: string;
  ontake: (key: string) => void;
  onclick: (key: string) => void;
  ondblclick?: (key: string) => void;
  /** Has the rows be dragged. */
  ondragstart?: (event: DragEvent, item: Item) => void;
  ondragend?: () => void;
  /** What it says when nothing is found. */
  none: string;
  box?: Attachment<HTMLInputElement>;
  /** What shows the icon of one, by its path, in place of the picture itself. */
  picture?: Snippet<[path: string]>;
};

let {
  label,
  finds,
  text = $bindable(),
  items,
  at = $bindable(),
  chosen,
  ontake,
  onclick,
  ondblclick,
  ondragstart,
  ondragend,
  none,
  box,
  picture,
}: Props = $props();

const rowHeight = 22;
let list: LongList<Item> | undefined = $state();
const index = $derived(
  Math.max(
    items.findIndex(({ key }) => key === at),
    0,
  ),
);
const lit = $derived(items[index]?.key);

$effect(() => list?.show(index));

function onkeydown(event: KeyboardEvent): void {
  if (event.isComposing) return;
  const step = { ArrowUp: -1, ArrowDown: 1 }[event.key];
  if (step !== undefined) at = items[index + step]?.key ?? at;
  else if (event.key === "Enter" && lit !== undefined) ontake(lit);
  else return;
  event.preventDefault();
}
</script>

<div class="flex min-h-0 flex-1 flex-col gap-1">
  <input
    class="w-full px-1.5 {boxLook()}"
    placeholder={finds}
    aria-label={finds}
    spellcheck="false"
    autocomplete="off"
    bind:value={text}
    {onkeydown}
    {@attach box}
  />
  {#if items.length === 0}<p class="m-0 px-1.5 text-muted">{none}</p>{/if}
  <LongList
    {label}
    role="listbox"
    {items}
    keyOf={({ key }) => key}
    {rowHeight}
    bind:this={list}
    {onkeydown}
  >
    {#snippet row(item)}
      {@const { key, name, note, icon } = item}
      {@const on = key === (chosen ?? lit)}
      <button
        type="button"
        role="option"
        tabindex="-1"
        aria-selected={on}
        class="flex w-full items-center gap-1.5 rounded-ui px-1.5 text-left {on
          ? 'bg-selection text-normal'
          : key === lit
            ? 'bg-hover text-normal'
            : 'text-soft hover:bg-hover'}"
        style:height="{rowHeight}px"
        title={name}
        draggable={ondragstart !== undefined}
        onpointerdown={(event) => {
          // A press that may become a drag has to go through.
          if (!ondragstart) event.preventDefault();
        }}
        onclick={() => onclick(key)}
        ondblclick={() => ondblclick?.(key)}
        ondragstart={(event) => ondragstart?.(event, item)}
        {ondragend}
      >
        {#if icon}{#if picture}{@render picture(icon)}{:else}<Picture path={icon} class="size-4" />{/if}{/if}
        <span class="min-w-0 flex-1 truncate">{name}</span>
        {#if note}<span class="font-mono text-mono text-faint">{note}</span>{/if}
      </button>
    {/snippet}
  </LongList>
</div>
