<script lang="ts">
/**
 * The row of a value: a bar when the map changes it, its name, and its value, which starts right after the names as World Editor
 * has it (mdlsvensson, 2026-10-27). The names are as wide as `--names` says, which the list that it is in sets.
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import type { Snippet } from "svelte";
import type { HTMLAttributes } from "svelte/elements";

type Props = {
  label: string;
  /** What stands small after its name, such as its id. */
  note?: string;
  /** Whether the map changes the value. */
  changed?: boolean;
  /** Whether it is the one selected. Without this none is, and the row stands out while the cursor is in it. */
  selected?: boolean;
  /** Whether it is only shown here, and changed elsewhere. */
  aside?: boolean;
  /** Whether it is a part of the value above it. */
  inset?: boolean;
  /** For a value with parts: whether they show. The arrow beside its name, and the name, switch that. */
  open?: boolean | undefined;
  onswitch?: (() => void) | undefined;
  /** What the arrow does now. */
  switchName?: string;
  /** What the mouse over the value tells. */
  hint?: string | undefined;
  /** Why the last value was refused; "" when it was not. */
  problem?: string;
  /** What World Editor warns of. */
  warning?: string | null | undefined;
  children: Snippet;
} & Pick<
  HTMLAttributes<HTMLElement>,
  "title" | "onfocusin" | "onpointerdown" | "onmousedown" | "ondblclick" | "oncontextmenu"
>;

let {
  label,
  note = "",
  changed = false,
  selected,
  aside = false,
  inset = false,
  open,
  onswitch,
  switchName,
  hint,
  problem = "",
  warning = null,
  children,
  ...rest
}: Props = $props();

/** Whether a press on its name does something. */
const pressable = $derived(selected !== undefined || onswitch !== undefined);
const look = $derived.by(() => {
  if (aside) return "opacity-50";
  if (selected) return "bg-selection";
  return selected === undefined
    ? "not-focus-within:hover:bg-raised focus-within:bg-selection"
    : "hover:bg-raised";
});
</script>

<div
  class="group grid min-h-6 grid-cols-[8px_var(--names)_minmax(var(--least-value,120px),1fr)] items-center border-b border-line-faint {look}"
  role="group"
  aria-label={label}
  data-changed={(changed && !aside) || undefined}
  {...rest}
>
  {#if open === undefined}
    <span class="h-full w-[3px] justify-self-center {changed ? 'bg-changed' : ''}"></span>
  {:else}
    <!-- In the gutter, so that the name is level with the other names (mdlsvensson, 2026-10-28). -->
    <button
      type="button"
      class="flex h-full items-center justify-center focus:outline-none {changed
        ? 'text-changed'
        : 'text-faint hover:text-normal'}"
      title={switchName}
      aria-label={switchName}
      aria-expanded={open}
      onclick={onswitch}
    >
      {#if open}<ChevronDown size={10} />{:else}<ChevronRight size={10} />{/if}
    </button>
  {/if}
  <svelte:element
    this={pressable ? "button" : "span"}
    type={pressable ? "button" : undefined}
    class="flex cursor-default items-center self-stretch border-r border-line-faint pr-2 text-left focus:outline-none {selected
      ? 'text-normal [&_*]:text-inherit'
      : ''} {inset ? 'pl-5 text-muted' : 'pl-0.5'}"
    onclick={onswitch}
    role={undefined}
  >
    {label}
    {#if note}<span class="ml-1.5 font-mono text-mono text-faint">{note}</span>{/if}
  </svelte:element>
  <span class="flex min-w-0 items-center gap-1 px-1" title={hint}>
    {@render children()}
  </span>
  {#if problem}
    <span class="col-start-2 col-end-4 pr-2 pb-1.5 text-warning" role="alert">{problem}</span>
  {:else if warning}
    <span class="col-start-2 col-end-4 pr-2 pb-1.5 text-warning">{warning}</span>
  {/if}
</div>
