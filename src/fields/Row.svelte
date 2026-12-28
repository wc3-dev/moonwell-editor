<script lang="ts">
/**
 * The row of a field or of a total of dice, with ↺ to put it back to the standard. A favourite is edited among the favourites,
 * and only shown where it usually is (mdlsvensson, 2026-11-02).
 */
import type { ComponentProps } from "svelte";
import { t } from "../controls/index.ts";
import { ValueRow } from "../values/index.ts";
import type { FieldPanel } from "./panel.svelte.ts";
import ResetButton from "./ResetButton.svelte";
import { type Item, isChanged, isTotal } from "./rows.ts";

type Props = {
  panel: FieldPanel;
  item: Item;
  /** What it says as standard. */
  standard: string;
  /** Why the last value was refused; "" when it was not. */
  problem: string;
} & Pick<
  ComponentProps<typeof ValueRow>,
  "aside" | "inset" | "open" | "onswitch" | "warning" | "onmousedown" | "ondblclick" | "children"
>;

let {
  panel,
  item,
  standard,
  problem = $bindable(),
  aside = false,
  open,
  children,
  ...rest
}: Props = $props();

const changed = $derived(isChanged(item));
const select = () => panel.select(item);
</script>

<ValueRow
  label={item.label}
  note={panel.showIds && !isTotal(item) ? item.id : ""}
  {changed}
  selected={!aside && panel.isSelected(item)}
  {aside}
  {open}
  switchName={open ? t("fields.hideDice") : t("fields.showDice")}
  title={aside ? t("fields.aside") : undefined}
  hint={changed && !aside ? t("field.standard", { value: standard || t("field.empty") }) : undefined}
  {problem}
  onfocusin={select}
  onpointerdown={select}
  {...rest}
  oncontextmenu={(event) => {
    event.preventDefault();
    panel.showMenu(item, { x: event.clientX, y: event.clientY });
  }}
>
  {@render children()}
  {#if changed && panel.editable && !aside}
    <!-- At the row's right end (mdlsvensson, 2026-10-29). -->
    <ResetButton {panel} {item} {standard} class="ml-auto" bind:problem />
  {/if}
</ValueRow>
