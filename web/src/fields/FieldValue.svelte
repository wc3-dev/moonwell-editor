<script lang="ts">
/**
 * A field's value at one level, to edit: by its type a number, a text, True or False, a choice, flags or objects. A value the
 * core refuses is told in `problem`. Where it cannot be edited, it is only shown.
 */
import { untrack } from "svelte";
import type { FieldView } from "../bridge/index.ts";
import { Select } from "../controls/index.ts";
import FlagsBox from "./FlagsBox.svelte";
import { boxLook } from "./looks.ts";
import NumberBox from "./NumberBox.svelte";
import ObjectsBox from "./ObjectsBox.svelte";
import type { FieldPanel } from "./panel.svelte.ts";
import { refusals } from "./refusals.svelte.ts";
import Switch from "./Switch.svelte";
import TextBox from "./TextBox.svelte";
import { entryOf } from "./values.ts";

type Props = {
  panel: FieldPanel;
  field: FieldView;
  editable: boolean;
  /** Whether it is in a cell of a grid, which it fills. */
  inCell?: boolean;
  /** Why the last value was refused; "" when it was not. */
  problem?: string;
};

let { panel, field, editable, inCell = false, problem = $bindable("") }: Props = $props();

const editor = $derived(panel.values.editorOf(field));
const list = $derived(panel.values.listOf(field));
const empty = $derived(panel.values.emptyOf(field));
const text = $derived(panel.values.textOf(field));
const look = $derived(
  boxLook({
    wrong: problem !== "" || field.warning !== null,
    changed: field.changed,
    selected: panel.isSelected(field),
  }),
);

const refused = refusals(() => panel);

/** Sends a value. True once the field has it. */
async function set(value: string): Promise<boolean> {
  problem = refused((await panel.set([{ field, value }])) ?? "");
  return problem === "";
}
const dropped = () => {
  problem = refused("");
};

// Another value, such as an undo's, is not the one that was refused.
const value = $derived(field.value);
$effect(() => {
  value;
  untrack(dropped);
});
</script>

{#if editor === "objects"}
  <ObjectsBox {panel} {field} {inCell} set={editable ? set : undefined} />
{:else if !editable}
  <span
    class="block truncate px-1.5 py-px font-mono text-mono {inCell ? 'max-w-56' : 'max-w-full'} {field.changed
      ? 'text-changed'
      : 'text-normal'}"
    title={text}>{text}</span
  >
{:else if editor === "number"}
  <NumberBox {field} {look} {empty} {inCell} {set} {dropped} wrong={problem !== ""} />
{:else if editor === "switch"}
  <Switch {field} {look} values={panel.values} {set} />
{:else if editor === "choice" && list}
  <Select
    label={field.label}
    options={list.entries}
    value={entryOf(list, field.value)?.value ?? field.value}
    missing={field.value === "" ? empty : field.value}
    snug={!inCell}
    class={look}
    data-field="{field.id}:{field.level}"
    onpick={set}
  />
{:else if editor === "flags" && list}
  <FlagsBox {field} {list} {text} {look} {inCell} {set} />
{:else}
  <TextBox {field} {look} {empty} {inCell} {set} {dropped} wrong={problem !== ""} />
{/if}
