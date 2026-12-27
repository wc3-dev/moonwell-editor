<script lang="ts">
/**
 * The row of a field or of a total of dice: a bar when the map changes it, its name, its value, and ↺ to put it back to the
 * standard. A favourite is edited among the favourites, and only shown where it usually is (mdlsvensson, 2026-11-02).
 */
import ChevronDown from "@lucide/svelte/icons/chevron-down";
import ChevronRight from "@lucide/svelte/icons/chevron-right";
import type { Snippet } from "svelte";
import type { HTMLAttributes } from "svelte/elements";
import { t } from "../controls/index.ts";
import type { FieldPanel } from "./panel.svelte.ts";
import ResetButton from "./ResetButton.svelte";
import { type Item, isChanged, isTotal } from "./rows.ts";

type Props = {
  panel: FieldPanel;
  item: Item;
  /** What it says as standard. */
  standard: string;
  /** Whether it is only shown here. */
  aside: boolean;
  /** Whether it is one of a total's dice, under the total. */
  inset?: boolean;
  /** For a total: whether its dice show. The arrow beside its name, and the name, switch that. */
  open?: boolean;
  onswitch?: () => void;
  /** Why the last value was refused; "" when it was not. */
  problem: string;
  /** What World Editor warns of. */
  warning?: string | null;
  children: Snippet;
} & Pick<HTMLAttributes<HTMLElement>, "onmousedown" | "ondblclick">;

let {
  panel,
  item,
  standard,
  aside,
  inset = false,
  open,
  onswitch,
  problem = $bindable(),
  warning = null,
  children,
  ...rest
}: Props = $props();

const changed = $derived(isChanged(item));
const selected = $derived(!aside && panel.isSelected(item));
const partsName = $derived(open ? t("fields.hideDice") : t("fields.showDice"));

const select = () => panel.select(item);
</script>

<div
  class="group grid min-h-6 grid-cols-[8px_var(--names)_minmax(120px,1fr)] items-center border-b border-line-faint {aside
    ? 'opacity-50'
    : selected
      ? 'bg-selection'
      : 'hover:bg-raised'}"
  role="group"
  aria-label={item.label}
  title={aside ? t("fields.aside") : undefined}
  data-changed={(changed && !aside) || undefined}
  onfocusin={select}
  onpointerdown={select}
  {...rest}
  oncontextmenu={(event) => {
    event.preventDefault();
    panel.showMenu(item, { x: event.clientX, y: event.clientY });
  }}
>
  {#if open === undefined}
    <span class="h-full w-[3px] justify-self-center {changed ? 'bg-changed' : ''}"></span>
  {:else}
    <!-- In the gutter, so that the total's name is level with the other names (mdlsvensson, 2026-10-28). -->
    <button
      type="button"
      class="flex h-full items-center justify-center focus:outline-none {changed
        ? 'text-changed'
        : 'text-faint hover:text-normal'}"
      title={partsName}
      aria-label={partsName}
      aria-expanded={open}
      onclick={onswitch}
    >
      {#if open}<ChevronDown size={10} />{:else}<ChevronRight size={10} />{/if}
    </button>
  {/if}
  <button
    type="button"
    class="flex cursor-default items-center self-stretch border-r border-line-faint pr-2 text-left focus:outline-none {selected
      ? 'text-normal [&_*]:text-inherit'
      : ''} {inset ? 'pl-5 text-muted' : 'pl-0.5'}"
    onclick={onswitch}
  >
    {item.label}
    {#if panel.showIds && !isTotal(item)}
      <span class="ml-1.5 font-mono text-mono text-faint">{item.id}</span>
    {/if}
  </button>
  <!-- The value starts right after the names, as World Editor has it (mdlsvensson, 2026-10-27). -->
  <span
    class="flex min-w-0 items-center gap-1 px-1"
    title={changed && !aside ? t("field.standard", { value: standard || t("field.empty") }) : undefined}
  >
    {@render children()}
    {#if changed && panel.editable && !aside}
      <!-- At the row's right end (mdlsvensson, 2026-10-29). -->
      <ResetButton {panel} {item} {standard} class="ml-auto" bind:problem />
    {/if}
  </span>
  {#if problem}
    <span class="col-start-2 col-end-4 pr-2 pb-1.5 text-warning" role="alert">{problem}</span>
  {:else if warning}
    <span class="col-start-2 col-end-4 pr-2 pb-1.5 text-warning">{warning}</span>
  {/if}
</div>
