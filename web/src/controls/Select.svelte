<script module lang="ts">
/** A choice of a dropdown. */
export type Option = {
  value: string;
  label: string;
  /** The heading it is listed under, with the ones around it that have the same. */
  group?: string | null;
  /** A short mark after its name. */
  badge?: string | undefined;
};
</script>

<script lang="ts">
/**
 * A dropdown in the page's colours (mdlsvensson, 2026-10-27), on Bits UI's select (mdlsvensson, 2026-10-28): a button that
 * opens the list on it, or above it when there is no room below, as one shape (`.dropdown` in base.css). The list takes the
 * arrows, Home, End, Enter, Esc and typed letters. The button alone takes no letters: they are the page's.
 */
import { icons } from "./icons.ts";
import { Select } from "bits-ui";
import type { Snippet } from "svelte";
import type { HTMLButtonAttributes } from "svelte/elements";
import Badge from "./Badge.svelte";
import { menuOpens } from "./dialogs.ts";
import { Underway } from "./underway.svelte.ts";

type Props = {
  /** Its name for screen readers. */
  label: string;
  options: Option[];
  value: string;
  /** Takes another. When it gives a promise, the page has the choice once that ends. */
  onpick: (value: string) => unknown;
  /** What the button shows for a value that is not among the options. */
  missing?: string;
  disabled?: boolean;
  /**
   * As wide as the choice it shows, and while it is open as the widest (mdlsvensson, 2026-10-29). Without it, it fills the
   * place it is in.
   */
  snug?: boolean;
  /** What stands before a choice's name, by its value. */
  leading?: Snippet<[string]>;
  /** The button's border, background and text. */
  class?: string;
} & Pick<HTMLButtonAttributes, "title"> & { "data-field"?: string };

let {
  label,
  options,
  value,
  onpick,
  missing = value,
  disabled = false,
  snug = false,
  leading,
  class: look = "border-transparent bg-field text-normal hover:border-muted",
  ...rest
}: Props = $props();

let open = $state(false);

const shown = $derived(options.find((option) => option.value === value));
const underway = new Underway<string>();

$effect(() => {
  if (!open) return;
  return menuOpens(() => {
    open = false;
  });
});
</script>

<!-- It has the value it is given, or the one on its way: what is picked and not taken over can be picked again. With `items`, Bits UI would have any key
     that is pressed on the closed button pick a choice by its first letters, whatever else the key does. -->
<Select.Root
  type="single"
  bind:value={() => underway.last(value), (picked) => void underway.send(picked, onpick)}
  bind:open
  {disabled}
>
  <Select.Trigger
    class="dropdown flex min-w-0 cursor-pointer items-center gap-1 rounded-ui border py-px pr-1 pl-1.5 text-left focus:border-solid focus:border-accent focus:outline-none disabled:cursor-default disabled:text-faint {snug
      ? 'max-w-full'
      : 'w-full'} {look}"
    aria-label={label}
    {...rest}
  >
    {@render leading?.(value)}
    <span class="grid min-w-0 flex-1">
      <span class="col-start-1 row-start-1 truncate">{shown?.label ?? missing}</span>
      {#if snug && open}
        <!-- The list is under the whole button, so the button is as wide as the widest choice. -->
        {#each options as option, index (index)}
          <span class="invisible col-start-1 row-start-1 truncate" aria-hidden="true">{option.label}</span>
        {/each}
      {/if}
    </span>
    <Badge text={shown?.badge} class="ml-auto" />
    <icons.chevronDown size={12} class="shrink-0 text-faint" />
  </Select.Trigger>
  <Select.Portal>
    <Select.Content
      side="bottom"
      align="start"
      collisionPadding={8}
      data-popup
      class="dropdown-list z-40 w-max max-w-[360px] rounded-ui border border-line bg-panel p-0.5 text-soft outline-none"
    >
      <Select.Viewport class="max-h-[min(306px,calc(max(200px,var(--bits-select-content-available-height))_-_6px))]">
        <!-- By their place: one value can be under two headings. -->
        {#each options as option, index (index)}
          {#if option.group && option.group !== options[index - 1]?.group}
            <div class="px-1 pt-1.5 pb-0.5 text-small text-faint" role="presentation">{option.group}</div>
          {/if}
          <Select.Item
            value={option.value}
            label={option.label}
            class="flex cursor-pointer items-center gap-1 py-0.5 pr-2 outline-none data-highlighted:bg-selection data-highlighted:text-normal data-selected:text-accent-text {option.group
              ? 'pl-3'
              : 'pl-1'}"
          >
            {@render leading?.(option.value)}
            <span class="truncate" title={option.label}>{option.label}</span>
            <Badge text={option.badge} class="ml-auto" />
          </Select.Item>
        {/each}
      </Select.Viewport>
    </Select.Content>
  </Select.Portal>
</Select.Root>
