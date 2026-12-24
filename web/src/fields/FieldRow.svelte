<script lang="ts">
/** The row of a field without levels. */
import type { FieldView } from "../bridge/index.ts";
import { Picture } from "../lists/index.ts";
import CommandCard from "./CommandCard.svelte";
import FieldValue from "./FieldValue.svelte";
import FilePicker from "./FilePicker.svelte";
import type { FieldPanel } from "./panel.svelte.ts";
import Row from "./Row.svelte";
import { buttonOf, isLong } from "./rows.ts";
import { turned } from "./values.ts";

type Props = {
  panel: FieldPanel;
  field: FieldView;
  /** Whether it is only shown here. */
  aside: boolean;
  /** Whether it is one of a total's dice, under the total. */
  inset?: boolean;
};

let { panel, field, aside, inset = false }: Props = $props();

let problem = $state("");
const editable = $derived(panel.editable && !aside);
const button = $derived(buttonOf(field, panel.object?.fields ?? []));

async function set(values: Parameters<FieldPanel["set"]>[0]): Promise<void> {
  problem = (await panel.set(values)) ?? "";
}

/**
 * A double click anywhere on a field that is true or false turns it (mdlsvensson, 2026-10-29). On the word itself its two
 * clicks do already.
 */
function turn({ target }: MouseEvent): void {
  if (!editable || field.type !== "bool" || !(target instanceof Element)) return;
  if (target.closest("[aria-pressed]")) return;
  getSelection()?.removeAllRanges();
  void set([{ field, value: turned(field) }]);
}
</script>

<Row
  {panel}
  item={field}
  standard={panel.values.standardOf(field)}
  {aside}
  {inset}
  bind:problem
  warning={field.warning}
  ondblclick={turn}
>
  {#if field.asset === "icon"}
    <!-- The icon the field names (mdlsvensson, 2026-10-27). -->
    <Picture path={field.value} />
  {/if}
  <span class="min-w-0 {isLong(field) ? 'flex-1' : ''}">
    <FieldValue {panel} {field} {editable} bind:problem />
  </span>
  {#if editable && button}
    <CommandCard
      place={button}
      onpick={(x, y) =>
        set([
          { field: button.x, value: String(x) },
          { field: button.y, value: String(y) },
        ])}
    />
  {/if}
  {#if editable && (field.asset === "icon" || field.asset === "model")}
    <FilePicker {panel} {field} kind={field.asset} onpick={(value) => set([{ field, value }])} />
  {/if}
</Row>
