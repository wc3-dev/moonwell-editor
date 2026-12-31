<script lang="ts">
/**
 * A field's value at one level, to edit: by its type a number, a text, True or False, a choice, flags, objects, a colour or a table
 * of numbers. A value the core refuses is told in `problem`. Where it cannot be edited, it is only shown.
 */
import { untrack } from "svelte";
import type { FieldView } from "../bridge/index.ts";
import { NumberBox, Select, TextInput, t } from "../controls/index.ts";
import { kindsOf } from "../lists/index.ts";
import { ColorBox, ObjectsBox, Switch, typeLook, valueLook } from "../values/index.ts";
import FlagsBox from "./FlagsBox.svelte";
import type { FieldPanel } from "./panel.svelte.ts";
import { refusals } from "./refusals.svelte.ts";
import { hasLines } from "./rows.ts";
import TableBox from "./TableBox.svelte";
import { entryOf, idsOf, turned } from "./values.ts";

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
const place = $derived(`${field.id}:${field.level}`);
const box = $derived({
  wrong: problem !== "" || field.warning !== null,
  changed: field.changed,
  selected: panel.isSelected(field),
});

const refused = refusals(() => panel);
// Its box can send what is typed as it goes, when another object shows already.
const of = untrack(() => panel.object);

/** Sends a value. True once the field has it. */
async function set(value: string): Promise<boolean> {
  problem = refused((await panel.set([{ field, value }], of)) ?? "");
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
  <ObjectsBox
    lists={panel.lists}
    label={field.label}
    kinds={kindsOf(field.listOf)}
    ids={idsOf(field.value)}
    one={field.type === "objectRef"}
    nameOf={(id) => panel.values.nameOf(field, id)}
    onset={editable ? (ids) => set(ids.join(",")) : undefined}
    onopen={(kind, id) => panel.open(kind, id)}
    showIds={panel.showIds}
    wrong={field.warning !== null}
    changed={field.changed}
    {inCell}
    data-field={place}
  />
{:else if !editable}
  <span
    class="block truncate px-1.5 py-px font-mono text-mono {inCell ? 'max-w-56' : 'max-w-full'} {field.changed
      ? 'text-changed'
      : 'text-normal'}"
    title={text}>{text}</span
  >
{:else if editor === "number"}
  <NumberBox
    label={field.label}
    shown={field.type === "float" ? panel.values.realOf(field.value) : field.value}
    now={Number(field.value)}
    whole={field.type === "int"}
    wide={inCell}
    class={typeLook(box)}
    placeholder={empty}
    data-field={place}
    wrong={problem !== ""}
    {set}
    {dropped}
  />
{:else if editor === "switch"}
  <Switch
    label={field.label}
    on={field.value === "1"}
    says={text}
    look={valueLook(box)}
    data-field={place}
    onset={() => set(turned(panel.newest(field)))}
  />
{:else if editor === "choice" && list}
  <Select
    label={field.label}
    options={list.entries}
    value={entryOf(list, field.value)?.value ?? field.value}
    missing={field.value === "" ? empty : field.value}
    snug={!inCell}
    class={valueLook(box)}
    data-field={place}
    onpick={set}
  />
{:else if editor === "color"}
  <span class="flex items-center">
    <ColorBox label={field.label} colors={[field.value]} class="w-14 shrink-0" of={place} data-field={place} onpick={set} />
    <span class="font-mono text-mono {field.changed ? 'text-changed' : 'text-normal'}">{text}</span>
  </span>
{:else if editor === "table" && list}
  <TableBox {field} {list} {problem} {set} {dropped} />
{:else if editor === "flags" && list}
  <FlagsBox {field} {list} {text} look={valueLook(box)} {inCell} {set} />
{:else}
  <!-- A file shows by the names of the objects that have it, as World Editor shows it, and by its path while it is edited
       (mdlsvensson, 2026-10-27). -->
  <TextInput
    label={field.label}
    value={field.value}
    resting={field.fileNames}
    placeholder={empty || t("field.empty")}
    lines={hasLines(field)}
    maxlength={field.maxLength ?? undefined}
    spellcheck={field.asset === null}
    look={() => typeLook(box)}
    fit={inCell ? "cell" : "text"}
    data-field={place}
    onset={set}
    {dropped}
  />
{/if}
