<script lang="ts">
/** The cell of a field at one level, in the table of the levels. */
import type { FieldView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import FieldValue from "./FieldValue.svelte";
import type { FieldPanel } from "./panel.svelte.ts";
import ResetButton from "./ResetButton.svelte";
import { turned } from "./values.ts";

type Props = { panel: FieldPanel; field: FieldView; editable: boolean };

let { panel, field, editable }: Props = $props();

let problem = $state("");
const standard = $derived(panel.values.standardOf(field));
const selected = $derived(editable && panel.isSelected(field));

const select = () => panel.select(field);

/** A double click turns a cell that is true or false, as it does a row (mdlsvensson, 2026-10-29). */
async function turn({ target }: MouseEvent): Promise<void> {
  if (!editable || field.type !== "bool" || !(target instanceof Element)) return;
  if (target.closest("[aria-pressed]")) return;
  problem = (await panel.set([{ field, value: turned(field) }])) ?? "";
}

const title = $derived(
  [
    field.changed ? t("field.standard", { value: standard || t("field.empty") }) : "",
    field.warning ?? "",
  ]
    .filter(Boolean)
    .join("\n"),
);
</script>

<td
  aria-colindex={field.level + 1}
  class="group border p-0 align-middle {field.warning || problem ? 'border-warning' : 'border-line-faint'} {selected
    ? 'bg-selection'
    : ''} {!editable && field.warning ? 'bg-warning-background' : ''}"
  title={title || undefined}
  onfocusin={select}
  onpointerdown={select}
  ondblclick={turn}
  oncontextmenu={(event) => {
    event.preventDefault();
    panel.showMenu(field, { x: event.clientX, y: event.clientY });
  }}
>
  <span class="flex items-center">
    <span class="min-w-0 flex-1">
      <FieldValue {panel} {field} {editable} inCell bind:problem />
    </span>
    {#if field.changed && editable}
      <ResetButton
        {panel}
        item={field}
        {standard}
        class="opacity-40 group-hover:opacity-100 focus:opacity-100"
        bind:problem
      />
    {/if}
  </span>
  {#if problem}
    <span class="block max-w-56 px-1.5 pb-0.5 text-small whitespace-normal text-warning" role="alert">{problem}</span>
  {/if}
</td>
